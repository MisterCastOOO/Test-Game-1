using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

// Data and runtime effects for character creation (presets, skill points, traits, spawn areas).
public static class YardCharacterData
{
    public class GearEntry
    {
        public string id;
        public int count;
    }

    public class PresetDef
    {
        public string id;
        public string name;
        public string subtitle;
        public bool isWilderness;
        public bool allowAreaChoice;
        public int defaultAreaIndex;
        public int[] skillPoints; // length 4: Woodcutting, Mining, Combat, Cooking
        public GearEntry[] gear;
        public string openingStory;
    }

    public class SpawnAreaDef
    {
        public string id;
        public string name;
        public Vector2 offsetTiles;
    }

    public class TraitDef
    {
        public string id;
        public string name;
        public int pointDelta; // negative = costs points (good trait), positive = grants points (bad trait)
        public string description;
    }

    [Serializable]
    public class Choice
    {
        public string presetId = "wanderer";
        public string spawnAreaId = "clearing";
        public string openingStory = "";
        public int[] skillLevels = new int[4];
        public List<string> traits = new List<string>();
        public bool isWilderness;
    }

    public static readonly SpawnAreaDef[] SpawnAreas =
    {
        new SpawnAreaDef { id = "clearing", name = "Clearing (Center)", offsetTiles = new Vector2(0f, 0f) },
        new SpawnAreaDef { id = "forest_edge", name = "Forest Edge", offsetTiles = new Vector2(12f, 8f) },
        new SpawnAreaDef { id = "rocky_rise", name = "Rocky Rise", offsetTiles = new Vector2(-12f, 10f) },
        new SpawnAreaDef { id = "deep_woods", name = "Deep Woods", offsetTiles = new Vector2(18f, -14f) }
    };

    // Placeholder presets and stories until Torrence finalizes starting paths and regions.
    public static readonly PresetDef[] Presets =
    {
        new PresetDef
        {
            id = "wanderer",
            name = "Wanderer",
            subtitle = "Balanced traveler",
            defaultAreaIndex = 0,
            skillPoints = new[] { 1, 1, 1, 1 },
            gear = new[]
            {
                new GearEntry { id = "sword", count = 1 },
                new GearEntry { id = "skin", count = 1 },
                new GearEntry { id = "bread", count = 2 },
                new GearEntry { id = "twig", count = 3 }
            },
            openingStory = "[Placeholder] You arrive at the clearing with a worn blade and a pack of provisions, ready to make your own way."
        },
        new PresetDef
        {
            id = "woodsman",
            name = "Woodsman",
            subtitle = "Forest survivor",
            defaultAreaIndex = 1,
            skillPoints = new[] { 3, 0, 1, 2 },
            gear = new[]
            {
                new GearEntry { id = "axe", count = 1 },
                new GearEntry { id = "skin", count = 1 },
                new GearEntry { id = "bread", count = 1 },
                new GearEntry { id = "thatch", count = 4 }
            },
            openingStory = "[Placeholder] Years of felling timber have left your arms steady and your pack light. The forest edge feels like home."
        },
        new PresetDef
        {
            id = "miner",
            name = "Miner",
            subtitle = "Stone & ore worker",
            defaultAreaIndex = 2,
            skillPoints = new[] { 1, 3, 2, 0 },
            gear = new[]
            {
                new GearEntry { id = "pick", count = 1 },
                new GearEntry { id = "skin", count = 1 },
                new GearEntry { id = "bread", count = 2 },
                new GearEntry { id = "stone", count = 3 }
            },
            openingStory = "[Placeholder] With a heavy pickaxe over your shoulder, you set out toward the rocky hills in search of stone and fortune."
        },
        new PresetDef
        {
            id = "wilderness",
            name = "Wilderness (Hard)",
            subtitle = "Nothing at all, +4 pts",
            isWilderness = true,
            defaultAreaIndex = 3,
            skillPoints = new[] { 0, 0, 0, 0 },
            gear = new GearEntry[0],
            openingStory = "[Placeholder] You wake alone in the deep woods with nothing to your name—only your wits and hard-earned skill."
        },
        new PresetDef
        {
            id = "blank",
            name = "Blank Sheet",
            subtitle = "Custom build",
            allowAreaChoice = true,
            defaultAreaIndex = 0,
            skillPoints = new[] { 0, 0, 0, 0 },
            gear = new[]
            {
                new GearEntry { id = "skin", count = 1 },
                new GearEntry { id = "bread", count = 1 }
            },
            openingStory = "[Placeholder] Your story is unwritten. Step into the world and forge your own path."
        }
    };

    public static TraitDef[] GetTraits()
    {
        YardTuning.CharacterCreationGroup t = Tuning();
        return new[]
        {
            new TraitDef
            {
                id = "strongBack",
                name = "Strong Back",
                pointDelta = -Mathf.Max(1, t.strongBackCost),
                description = "+" + Mathf.RoundToInt(t.strongBackExtraKg) + " kg carry weight"
            },
            new TraitDef
            {
                id = "fastLearner",
                name = "Fast Learner",
                pointDelta = -Mathf.Max(1, t.fastLearnerCost),
                description = "+" + Mathf.RoundToInt((t.fastLearnerXpMultiplier - 1f) * 100f) + "% skill XP"
            },
            new TraitDef
            {
                id = "weakStomach",
                name = "Weak Stomach",
                pointDelta = Mathf.Max(1, t.weakStomachBonus),
                description = "Hunger drains " + Mathf.RoundToInt((t.weakStomachHungerMultiplier - 1f) * 100f) + "% faster"
            },
            new TraitDef
            {
                id = "lightSleeper",
                name = "Light Sleeper",
                pointDelta = Mathf.Max(1, t.lightSleeperBonus),
                description = "Sleep restores " + Mathf.RoundToInt((1f - t.lightSleeperSleepRestoreMultiplier) * 100f) + "% less"
            }
        };
    }

    public static Choice Active { get; private set; }
    public static bool hasStartingPoint;
    public static Vector2 startingPoint;
    public static bool PendingNewCharacter { get; private set; }

    public static bool PendingPack { get; private set; }

    public static void SetPendingNew(Choice choice)
    {
        hasStartingPoint = false;
        Active = CloneChoice(choice);
        PendingNewCharacter = Active != null;
        PendingPack = Active != null;
    }

    public static void RestoreSaved(Choice choice)
    {
        hasStartingPoint = false;
        Active = CloneChoice(choice);
        PendingNewCharacter = false;
        PendingPack = false;
    }

    public static void Clear()
    {
        hasStartingPoint = false;
        Active = null;
        PendingNewCharacter = false;
        PendingPack = false;
    }

    public static void MarkPackApplied()
    {
        PendingPack = false;
    }

    public static void MarkNewCharacterApplied()
    {
        PendingNewCharacter = false;
    }

    static Choice CloneChoice(Choice src)
    {
        if (src == null) return null;
        var c = new Choice
        {
            presetId = src.presetId ?? "wanderer",
            spawnAreaId = src.spawnAreaId ?? "clearing",
            openingStory = src.openingStory ?? "",
            isWilderness = src.isWilderness,
            skillLevels = new int[4],
            traits = src.traits != null ? new List<string>(src.traits) : new List<string>()
        };
        if (src.skillLevels != null)
            for (int i = 0; i < 4 && i < src.skillLevels.Length; i++)
                c.skillLevels[i] = Mathf.Clamp(src.skillLevels[i], 0, 10);
        return c;
    }

    public static PresetDef FindPreset(string id)
    {
        for (int i = 0; i < Presets.Length; i++)
            if (Presets[i].id == id) return Presets[i];
        return Presets[0];
    }

    public static SpawnAreaDef FindSpawnArea(string id)
    {
        for (int i = 0; i < SpawnAreas.Length; i++)
            if (SpawnAreas[i].id == id) return SpawnAreas[i];
        return SpawnAreas[0];
    }

    public static bool HasTrait(string traitId)
    {
        if (Active == null || Active.traits == null) return false;
        return Active.traits.Contains(traitId);
    }

    public static float CarryLimitBonusKg()
    {
        return HasTrait("strongBack") ? Mathf.Max(0f, Tuning().strongBackExtraKg) : 0f;
    }

    public static float SkillXpMultiplier()
    {
        return HasTrait("fastLearner") ? Mathf.Max(1f, Tuning().fastLearnerXpMultiplier) : 1f;
    }

    public static float HungerDrainMultiplier()
    {
        return HasTrait("weakStomach") ? Mathf.Max(1f, Tuning().weakStomachHungerMultiplier) : 1f;
    }

    public static float SleepRestoreMultiplier()
    {
        return HasTrait("lightSleeper") ? Mathf.Clamp(Tuning().lightSleeperSleepRestoreMultiplier, 0.1f, 1f) : 1f;
    }

    public static YardTuning.CharacterCreationGroup Tuning()
    {
        return YardTuning.Current.charCreation != null ? YardTuning.Current.charCreation : new YardTuning.CharacterCreationGroup();
    }
}

// Project Zomboid-style Character Creation + World Seed setup panel inside MainMenu.
public class YardCharacterCreation : MonoBehaviour
{
    static readonly Color Ink = new Color(0.95f, 0.91f, 0.82f, 1f);
    static readonly Color Gold = new Color(0.86f, 0.72f, 0.38f, 1f);
    static readonly Color GoodGreen = new Color(0.55f, 0.88f, 0.55f, 1f);
    static readonly Color BadRed = new Color(0.94f, 0.52f, 0.48f, 1f);
    static readonly Color PanelBg = new Color(0.14f, 0.11f, 0.08f, 0.96f);
    static readonly Color Wood = new Color(0.28f, 0.20f, 0.12f, 1f);
    static readonly Color WoodSelected = new Color(0.48f, 0.36f, 0.16f, 1f);
    static readonly Color WoodHover = new Color(0.40f, 0.30f, 0.16f, 1f);

    Font font;
    GameObject root;
    InputField seedInput;
    Action onBack;
    Action<string, YardCharacterData.Choice> onConfirm;

    int presetIndex;
    int areaIndex;
    readonly int[] skillPoints = new int[4];
    readonly HashSet<string> selectedTraits = new HashSet<string>();
    bool confirmUnspentPending;

    readonly List<Image> presetButtons = new List<Image>();
    readonly List<Image> traitButtons = new List<Image>();
    readonly Text[] skillValueTexts = new Text[4];
    Text pointsText;
    Text areaText;
    Text gearText;
    Text storyText;
    Text statusText;

    public GameObject Build(Transform canvasTransform, Font uiFont, Action backCallback, Action<string, YardCharacterData.Choice> confirmCallback)
    {
        font = uiFont;
        onBack = backCallback;
        onConfirm = confirmCallback;

        root = new GameObject("CharacterCreationPanel");
        root.transform.SetParent(canvasTransform, false);
        var rt = root.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1620f, 940f);

        Label(root.transform, "New Game — Character & World Setup", 44, Gold, new Vector2(0f, 430f), new Vector2(1200f, 60f), FontStyle.Bold);
        Label(root.transform, "A new game replaces the saved slot only when you click Start Game.", 20, Ink, new Vector2(0f, 385f), new Vector2(1100f, 32f), FontStyle.Normal);

        // --- Left Column: Presets + Spawn Area + World Seed ---
        GameObject left = Box(root.transform, new Vector2(-530f, 45f), new Vector2(490f, 600f), PanelBg);
        Label(left.transform, "1. Starting Path", 28, Gold, new Vector2(0f, 265f), new Vector2(450f, 38f), FontStyle.Bold);

        presetButtons.Clear();
        for (int i = 0; i < YardCharacterData.Presets.Length; i++)
        {
            int idx = i;
            YardCharacterData.PresetDef p = YardCharacterData.Presets[i];
            Image img = Button(left.transform, p.name + "  —  " + p.subtitle, new Vector2(0f, 200f - i * 62f), () => SelectPreset(idx), 440f, 52f, 20);
            presetButtons.Add(img);
        }

        areaText = Label(left.transform, "Spawn Area: Clearing", 21, Ink, new Vector2(-60f, -120f), new Vector2(310f, 36f), FontStyle.Normal);
        areaText.alignment = TextAnchor.MiddleLeft;
        Button(left.transform, "Area", new Vector2(160f, -120f), CycleArea, 120f, 42f, 20);

        // World seed (from card/seed-new-game)
        Label(left.transform, "World Seed (optional)", 22, Gold, new Vector2(0f, -180f), new Vector2(440f, 32f), FontStyle.Bold);
        GameObject field = Box(left.transform, new Vector2(-72f, -228f), new Vector2(300f, 48f), new Color(0.20f, 0.15f, 0.10f, 1f));
        seedInput = field.AddComponent<InputField>();
        Text inputText = Label(field.transform, "", 22, Ink, Vector2.zero, new Vector2(276f, 40f), FontStyle.Normal);
        Text placeholder = Label(field.transform, "Blank = random", 22, new Color(Ink.r, Ink.g, Ink.b, 0.55f), Vector2.zero, new Vector2(276f, 40f), FontStyle.Italic);
        inputText.supportRichText = false;
        inputText.horizontalOverflow = HorizontalWrapMode.Overflow;
        inputText.verticalOverflow = VerticalWrapMode.Truncate;
        inputText.raycastTarget = false;
        placeholder.raycastTarget = false;
        seedInput.textComponent = inputText;
        seedInput.placeholder = placeholder;
        seedInput.lineType = InputField.LineType.SingleLine;
        YardTuning.SeedMenuGroup seedTuning = YardTuning.Current.seedMenu;
        seedInput.characterLimit = seedTuning != null ? Mathf.Clamp(seedTuning.maxSeedLength, 11, 200) : 40;
        Button(left.transform, "Random", new Vector2(155f, -228f), RollRandomSeed, 130f, 48f, 20);

        // --- Middle Column: Skill Points & Starting Gear ---
        GameObject mid = Box(root.transform, new Vector2(0f, 45f), new Vector2(500f, 600f), PanelBg);
        Label(mid.transform, "2. Skill Points", 28, Gold, new Vector2(0f, 265f), new Vector2(460f, 38f), FontStyle.Bold);
        pointsText = Label(mid.transform, "Points left: 6", 24, GoodGreen, new Vector2(0f, 220f), new Vector2(460f, 36f), FontStyle.Bold);

        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            float y = 150f - i * 66f;
            Text nameLbl = Label(mid.transform, YardSkills.Name(YardSkills.All[i]), 24, Ink, new Vector2(-115f, y), new Vector2(210f, 44f), FontStyle.Normal);
            nameLbl.alignment = TextAnchor.MiddleLeft;
            Button(mid.transform, "-", new Vector2(45f, y), () => ChangeSkill(idx, -1), 54f, 44f, 26);
            skillValueTexts[i] = Label(mid.transform, "0", 26, Gold, new Vector2(110f, y), new Vector2(60f, 44f), FontStyle.Bold);
            Button(mid.transform, "+", new Vector2(175f, y), () => ChangeSkill(idx, 1), 54f, 44f, 26);
        }

        Label(mid.transform, "Starting Gear", 24, Gold, new Vector2(0f, -135f), new Vector2(460f, 34f), FontStyle.Bold);
        gearText = Label(mid.transform, "", 20, Ink, new Vector2(0f, -205f), new Vector2(450f, 110f), FontStyle.Normal);
        gearText.alignment = TextAnchor.UpperCenter;

        // --- Right Column: Traits ---
        GameObject right = Box(root.transform, new Vector2(530f, 45f), new Vector2(490f, 600f), PanelBg);
        Label(right.transform, "3. Traits", 28, Gold, new Vector2(0f, 265f), new Vector2(450f, 38f), FontStyle.Bold);
        Label(right.transform, "Good traits cost points; bad traits grant points.", 19, Ink, new Vector2(0f, 225f), new Vector2(450f, 30f), FontStyle.Normal);

        traitButtons.Clear();
        YardCharacterData.TraitDef[] traits = YardCharacterData.GetTraits();
        for (int i = 0; i < traits.Length; i++)
        {
            YardCharacterData.TraitDef tr = traits[i];
            string sign = tr.pointDelta > 0 ? "+" + tr.pointDelta : tr.pointDelta.ToString();
            string label = tr.name + " (" + sign + " pts)\n" + tr.description;
            string tid = tr.id;
            Image img = Button(right.transform, label, new Vector2(0f, 135f - i * 96f), () => ToggleTrait(tid), 440f, 82f, 19);
            traitButtons.Add(img);
        }

        // --- Bottom Bar: Opening Story + Status + Back / Start ---
        GameObject storyBox = Box(root.transform, new Vector2(0f, -315f), new Vector2(1550f, 92f), PanelBg);
        storyText = Label(storyBox.transform, "", 21, Ink, Vector2.zero, new Vector2(1500f, 76f), FontStyle.Italic);

        statusText = Label(root.transform, "", 21, Gold, new Vector2(0f, -385f), new Vector2(1200f, 34f), FontStyle.Bold);
        Button(root.transform, "Back", new Vector2(-210f, -435f), () => { if (onBack != null) onBack(); }, 300f, 58f, 26);
        Button(root.transform, "Start Game", new Vector2(210f, -435f), TryConfirm, 340f, 58f, 26);

        ResetToDefaults();
        root.SetActive(false);
        return root;
    }

    public void Open()
    {
        ResetToDefaults();
        if (root != null) root.SetActive(true);
    }

    public void ShowError(string message)
    {
        if (statusText != null) statusText.text = message;
    }

    public void Close()
    {
        if (root != null) root.SetActive(false);
    }

    void ResetToDefaults()
    {
        if (seedInput != null) seedInput.text = "";
        selectedTraits.Clear();
        confirmUnspentPending = false;
        SelectPreset(0);
    }

    void SelectPreset(int index)
    {
        presetIndex = Mathf.Clamp(index, 0, YardCharacterData.Presets.Length - 1);
        YardCharacterData.PresetDef p = YardCharacterData.Presets[presetIndex];
        areaIndex = Mathf.Clamp(p.defaultAreaIndex, 0, YardCharacterData.SpawnAreas.Length - 1);
        for (int i = 0; i < 4; i++)
            skillPoints[i] = p.skillPoints != null && i < p.skillPoints.Length ? p.skillPoints[i] : 0;
        confirmUnspentPending = false;
        RefreshUi();
    }

    void CycleArea()
    {
        YardCharacterData.PresetDef p = YardCharacterData.Presets[presetIndex];
        if (!p.allowAreaChoice)
        {
            if (statusText != null) statusText.text = p.name + " always starts in " + YardCharacterData.SpawnAreas[areaIndex].name + ". Pick Blank Sheet to choose any area.";
            return;
        }
        areaIndex = (areaIndex + 1) % YardCharacterData.SpawnAreas.Length;
        confirmUnspentPending = false;
        RefreshUi();
    }

    void ChangeSkill(int idx, int delta)
    {
        int maxPer = Mathf.Clamp(YardCharacterData.Tuning().maxPointsPerSkill, 1, 10);
        int next = skillPoints[idx] + delta;
        if (next < 0 || next > maxPer) return;
        if (delta > 0 && RemainingPoints() <= 0)
        {
            if (statusText != null) statusText.text = "No skill points remaining. Lower another skill or pick a bad trait for points.";
            return;
        }
        skillPoints[idx] = next;
        confirmUnspentPending = false;
        RefreshUi();
    }

    void ToggleTrait(string traitId)
    {
        if (selectedTraits.Contains(traitId)) selectedTraits.Remove(traitId);
        else selectedTraits.Add(traitId);
        confirmUnspentPending = false;
        RefreshUi();
    }

    void RollRandomSeed()
    {
        int previous;
        bool hadPrevious = YardSave.SavedWorldSeed(out previous);
        int shown;
        bool hasShown = YardWorldGen.TryParseSeed(seedInput.text, out shown);
        int seed;
        do
        {
            seed = YardSave.RollWorldSeed(previous, hadPrevious);
        } while (hasShown && seed == shown);
        seedInput.text = seed.ToString(CultureInfo.InvariantCulture);
    }

    int RemainingPoints()
    {
        YardTuning.CharacterCreationGroup t = YardCharacterData.Tuning();
        YardCharacterData.PresetDef p = YardCharacterData.Presets[presetIndex];
        int total = Mathf.Max(0, t.baseSkillPoints) + (p.isWilderness ? Mathf.Max(0, t.wildernessBonusPoints) : 0);

        YardCharacterData.TraitDef[] traits = YardCharacterData.GetTraits();
        for (int i = 0; i < traits.Length; i++)
            if (selectedTraits.Contains(traits[i].id))
                total += traits[i].pointDelta;

        for (int i = 0; i < 4; i++)
            total -= skillPoints[i];
        return total;
    }

    void TryConfirm()
    {
        int rem = RemainingPoints();
        if (rem < 0)
        {
            if (statusText != null) statusText.text = "You have spent " + (-rem) + " too many points. Lower a skill or remove a good trait.";
            return;
        }
        if (rem > 0 && !confirmUnspentPending)
        {
            confirmUnspentPending = true;
            if (statusText != null) statusText.text = "You still have " + rem + " unspent point" + (rem == 1 ? "" : "s") + ". Click Start Game again to confirm.";
            return;
        }

        YardCharacterData.PresetDef p = YardCharacterData.Presets[presetIndex];
        YardCharacterData.SpawnAreaDef a = YardCharacterData.SpawnAreas[areaIndex];
        var choice = new YardCharacterData.Choice
        {
            presetId = p.id,
            spawnAreaId = a.id,
            openingStory = p.openingStory,
            isWilderness = p.isWilderness,
            skillLevels = new[] { skillPoints[0], skillPoints[1], skillPoints[2], skillPoints[3] },
            traits = new List<string>(selectedTraits)
        };
        if (onConfirm != null)
            onConfirm(seedInput != null ? seedInput.text : null, choice);
    }

    void RefreshUi()
    {
        YardCharacterData.PresetDef p = YardCharacterData.Presets[presetIndex];
        YardCharacterData.SpawnAreaDef a = YardCharacterData.SpawnAreas[areaIndex];
        int rem = RemainingPoints();

        for (int i = 0; i < presetButtons.Count; i++)
            presetButtons[i].color = i == presetIndex ? WoodSelected : Wood;

        YardCharacterData.TraitDef[] traits = YardCharacterData.GetTraits();
        for (int i = 0; i < traitButtons.Count && i < traits.Length; i++)
            traitButtons[i].color = selectedTraits.Contains(traits[i].id) ? WoodSelected : Wood;

        for (int i = 0; i < 4; i++)
            if (skillValueTexts[i] != null) skillValueTexts[i].text = skillPoints[i].ToString();

        if (pointsText != null)
        {
            pointsText.text = "Points remaining: " + rem + "  (max " + YardCharacterData.Tuning().maxPointsPerSkill + " per skill)";
            pointsText.color = rem < 0 ? BadRed : (rem == 0 ? Gold : GoodGreen);
        }

        if (areaText != null)
            areaText.text = "Spawn: " + a.name + (p.allowAreaChoice ? "" : " (preset)");

        if (gearText != null)
        {
            if (p.gear == null || p.gear.Length == 0)
            {
                gearText.text = "None (Wilderness hard mode — empty pack & hotbar)";
            }
            else
            {
                var parts = new List<string>();
                for (int i = 0; i < p.gear.Length; i++)
                    parts.Add(p.gear[i].id + " x" + p.gear[i].count);
                gearText.text = string.Join(", ", parts.ToArray());
            }
        }

        if (storyText != null) storyText.text = p.openingStory;
        if (statusText != null) statusText.text = "";
    }

    GameObject Box(Transform parent, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject("Box");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.color = color;
        return go;
    }

    Text Label(Transform parent, string text, int size, Color color, Vector2 pos, Vector2 sizeDelta, FontStyle style)
    {
        var go = new GameObject("Label");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = sizeDelta;
        var lbl = go.AddComponent<Text>();
        lbl.font = font;
        lbl.fontSize = size;
        lbl.fontStyle = style;
        lbl.alignment = TextAnchor.MiddleCenter;
        lbl.color = color;
        lbl.text = text;
        lbl.horizontalOverflow = HorizontalWrapMode.Wrap;
        lbl.verticalOverflow = VerticalWrapMode.Overflow;
        return lbl;
    }

    Image Button(Transform parent, string text, Vector2 pos, UnityEngine.Events.UnityAction click, float width, float height, int fontSize)
    {
        GameObject go = Box(parent, pos, new Vector2(width, height), Wood);
        var img = go.GetComponent<Image>();
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colors.pressedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
        colors.selectedColor = Color.white;
        btn.colors = colors;
        btn.onClick.AddListener(click);
        Text lbl = Label(go.transform, text, fontSize, Ink, Vector2.zero, new Vector2(width - 16f, height - 6f), FontStyle.Bold);
        lbl.alignment = TextAnchor.MiddleCenter;
        lbl.raycastTarget = false;
        return img;
    }
}
