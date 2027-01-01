using UnityEngine;

// One tuning table for the survival, combat, gathering, fire, and time numbers.
// The asset lives at Assets/SparringYard/Resources/YardTuning.asset. Select it in the
// Project window to change a value in the Inspector. Hover a field name to read its tooltip.
// If the asset is missing, the game uses the defaults written in this file, which are the
// same numbers the game had before the table existed.
[CreateAssetMenu(fileName = "YardTuning", menuName = "Sparring Yard/Tuning Table")]
public class YardTuning : ScriptableObject
{
    [System.Serializable]
    public class SurvivalGroup
    {
        // Max health. The player starts a new game at full health.
        [Tooltip("Max health. The player starts a new game at full health.")]
        public int maxHealth = 100;

        // Max thirst.
        [Tooltip("Max thirst (full bar).")]
        public int maxThirst = 100;

        // Max hunger.
        [Tooltip("Max hunger (full bar).")]
        public int maxHunger = 100;

        // Thirst at the start of a new game.
        [Tooltip("Thirst at the start of a new game.")]
        public int startThirst = 50;

        // Hunger at the start of a new game.
        [Tooltip("Hunger at the start of a new game.")]
        public int startHunger = 100;

        // Game hours for thirst to drain from full to empty.
        [Tooltip("Game hours for thirst to drain from full to empty.")]
        public float thirstEmptyHours = 20f;

        // Game hours for hunger to drain from full to empty.
        [Tooltip("Game hours for hunger to drain from full to empty.")]
        public float hungerEmptyHours = 36f;

        // Starvation starts when thirst or hunger is at or below this value.
        [Tooltip("Health starts draining when thirst or hunger is at or below this value.")]
        public int starvationThreshold = 10;

        // Game days for starvation to drain health from full to zero.
        [Tooltip("Game days for starvation to drain health from full to zero.")]
        public float starvationDays = 3f;

        // Starvation multiplier when both thirst and hunger are empty (0).
        [Tooltip("Starvation gets this much faster when both thirst and hunger are 0.")]
        public float bothEmptyMultiplier = 1.5f;
    }

    [System.Serializable]
    public class ConsumablesGroup
    {
        // Hunger restored by one bread.
        [Tooltip("Hunger restored by one bread.")]
        public int breadHunger = 50;

        // Thirst restored by one water skin.
        [Tooltip("Thirst restored by one water skin.")]
        public int waterSkinThirst = 50;

        // Health restored by one health potion.
        [Tooltip("Health restored by one health potion.")]
        public int potionHealth = 35;
    }

    [System.Serializable]
    public class CombatGroup
    {
        // Damage of one swing. Punches, axe swings, and pickaxe swings all use this.
        [Tooltip("Damage of one swing. Punches, axe swings, and pickaxe swings all use this.")]
        public int swingDamage = 20;

        // Seconds one attack animation lasts. The player cannot move during it.
        [Tooltip("Real seconds one attack lasts. The player cannot move during it.")]
        public float attackSeconds = 0.48f;

        // Seconds after the attack starts before the hit lands.
        [Tooltip("Real seconds after an attack starts before the hit lands.")]
        public float hitContactSeconds = 0.28f;

        // Skeleton max health.
        [Tooltip("Skeleton max health.")]
        public int skeletonMaxHealth = 80;

        // Damage of one skeleton hit.
        [Tooltip("Damage of one skeleton hit.")]
        public int skeletonDamage = 12;

        // Seconds a skeleton attack animation lasts.
        [Tooltip("Real seconds a skeleton attack lasts.")]
        public float skeletonAttackSeconds = 0.7f;

        // Seconds a skeleton waits after an attack before it can attack again.
        [Tooltip("Real seconds a skeleton waits after an attack before it can attack again.")]
        public float skeletonCooldownSeconds = 0.75f;
    }

    [System.Serializable]
    public class MovementGroup
    {
        // Walking speed in tiles per real second.
        [Tooltip("Walking speed, in tiles per real second.")]
        public float walkTilesPerSecond = 1.6f;

        // Running (hold Shift) speed multiplier on top of walking speed.
        [Tooltip("Running speed (hold Shift) as a multiple of walking speed.")]
        public float runMultiplier = 1.8f;
    }

    [System.Serializable]
    public class GatheringGroup
    {
        // Hits to break a bush.
        [Tooltip("Hits to break a bush.")]
        public int bushHits = 3;

        // Twigs dropped by a broken bush.
        [Tooltip("Twigs dropped by a broken bush.")]
        public int bushTwigs = 3;

        // Thatch dropped by a broken bush.
        [Tooltip("Thatch dropped by a broken bush.")]
        public int bushThatch = 2;

        // Axe hits to fell a standing pine.
        [Tooltip("Axe hits to fell a standing pine.")]
        public int pineHits = 3;

        // Axe hits to break up a felled pine.
        [Tooltip("Axe hits to break up a felled pine.")]
        public int felledPineHits = 3;

        // Logs dropped by a broken-up felled pine.
        [Tooltip("Logs dropped by a broken-up felled pine.")]
        public int felledPineLogs = 3;

        // Pickaxe hits to break a boulder.
        [Tooltip("Pickaxe hits to break a boulder.")]
        public int boulderHits = 3;

        // Stones dropped by a broken boulder.
        [Tooltip("Stones dropped by a broken boulder.")]
        public int boulderStones = 3;
    }

    [System.Serializable]
    public class FireGroup
    {
        // Game minutes one twig burns in a campfire.
        [Tooltip("Game minutes one twig burns in a campfire.")]
        public float twigBurnMinutes = 10f;

        // Game minutes one log burns in a campfire.
        [Tooltip("Game minutes one log burns in a campfire.")]
        public float logBurnMinutes = 60f;

        // How far from the player's feet a campfire can be placed or moved, in tiles.
        [Tooltip("How far from the player's feet a campfire can be placed or moved, in tiles.")]
        public float placementRangeTiles = 4f;
    }

    [System.Serializable]
    public class CraftingGroup
    {
        // Twigs needed to craft a campfire.
        [Tooltip("Twigs needed to craft a campfire.")]
        public int campfireTwigs = 6;

        // Thatch needed to craft a campfire.
        [Tooltip("Thatch needed to craft a campfire.")]
        public int campfireThatch = 2;

        // Flint needed to craft a fire starter.
        [Tooltip("Flint needed to craft a fire starter.")]
        public int starterFlint = 1;

        // Stones needed to craft a fire starter.
        [Tooltip("Stones needed to craft a fire starter.")]
        public int starterStones = 1;
    }

    [System.Serializable]
    public class TimeGroup
    {
        // Real seconds per game minute.
        [Tooltip("Real seconds per game minute.")]
        public float realSecondsPerGameMinute = 4f;

        // Hour the clock starts at on Day 1 (6 means 06:00).
        [Tooltip("Hour the clock starts at on Day 1. 6 means 06:00.")]
        public float startHour = 6f;

        // Game minutes skipped by [ or ].
        [Tooltip("Game minutes skipped by pressing [ (back) or ] (forward).")]
        public float skipMinutes = 60f;
    }

    [System.Serializable]
    public class FutureGroup
    {
        // Proposed values for later cards. Nothing reads these yet, so changing them does nothing.
        [Tooltip("PROPOSED, NOT USED YET. Planned stack limit. Changing it does nothing today.")]
        public int stackLimit = 99;

        [Tooltip("PROPOSED, NOT USED YET. Planned hunger restored by cooked meat. Changing it does nothing today.")]
        public int cookedMeatHunger = 45;

        [Tooltip("PROPOSED, NOT USED YET. Planned hunger restored by berries. Changing it does nothing today.")]
        public int berriesHunger = 8;

        [Tooltip("PROPOSED, NOT USED YET. Planned health restored per game hour of sleep. Changing it does nothing today.")]
        public float sleepHealthPerHour = 2f;

        [Tooltip("PROPOSED, NOT USED YET. Planned hour night starts (20 means 20:00). Changing it does nothing today.")]
        public float nightStartHour = 20f;

        [Tooltip("PROPOSED, NOT USED YET. Planned hour night ends (5 means 05:00). Changing it does nothing today.")]
        public float nightEndHour = 5f;
    }

    [System.Serializable]
    public class DurabilityGroup
    {
        [Tooltip("Successful hits a full axe from the starting chest lasts before breaking.")]
        public int axeDurability = 300;

        [Tooltip("Successful hits a full pickaxe from the starting chest lasts before breaking.")]
        public int pickaxeDurability = 300;

        [Tooltip("Successful hits a full crude axe lasts before breaking.")]
        public int crudeAxeDurability = 200;

        [Tooltip("Successful hits a full crude pickaxe lasts before breaking.")]
        public int crudePickaxeDurability = 200;

        [Tooltip("Durability removed by one successful hit on a tree, fallen log, or boulder.")]
        public int wearPerHit = 1;

        [Tooltip("Remaining durability fraction at or above which the bar is green (0.5 = 50%). Keep this higher than Bar Yellow Fraction.")]
        public float barGreenFraction = 0.5f;

        [Tooltip("Remaining durability fraction at or above which the bar is yellow (0.25 = 25%). Below this fraction the bar is red.")]
        public float barYellowFraction = 0.25f;

        [Tooltip("Color of the durability bar when remaining durability is at or above Bar Green Fraction.")]
        public Color barGreenColor = new Color(0.25f, 0.80f, 0.30f, 1f);

        [Tooltip("Color of the durability bar when remaining durability is at or above Bar Yellow Fraction and below Bar Green Fraction.")]
        public Color barYellowColor = new Color(0.95f, 0.82f, 0.15f, 1f);

        [Tooltip("Color of the durability bar when remaining durability is below Bar Yellow Fraction.")]
        public Color barRedColor = new Color(0.90f, 0.20f, 0.15f, 1f);

        [Tooltip("Stone used to fully repair one worn tool at a workbench.")]
        public int repairStones = 1;

        [Tooltip("Thatch used to fully repair one worn tool at a workbench.")]
        public int repairThatch = 1;

        [Tooltip("Where the temporary workbench sits, in tiles from the player's starting spot. X is right, Y is up.")]
        public Vector2 workbenchOffsetTiles = new Vector2(0.8f, -2.8f);

        [Tooltip("How close the player's feet must be to a workbench, in tiles, to repair tools.")]
        public float workbenchRangeTiles = 4.0f;

[Tooltip("Width in UI pixels of the hover text that shows a tool name and durability.")]
        public float tooltipWidth = 260f;

        [Tooltip("Height in UI pixels of the hover text that shows a tool name and durability.")]
        public float tooltipHeight = 48f;

        [Tooltip("Real seconds the broken-tool message stays on screen.")]
        public float messageSeconds = 3.0f;

        [Tooltip("Font size of the broken-tool message.")]
        public int messageFontSize = 28;

        [Tooltip("Height of the broken-tool message on screen, from 0 (bottom) to 1 (top).")]
        public float messageHeight = 0.25f;

        [Tooltip("Space on each side of the wear bar, as a fraction of the slot width.")]
        public float barInsetFraction = 0.1f;

        [Tooltip("Bottom edge of the durability bar, as a fraction of the slot height (0.04 = 4%). Matches the water skin bar.")]
        public float barBottomFraction = 0.04f;

        [Tooltip("Top edge of the durability bar, as a fraction of the slot height (0.12 = 12%). Matches the water skin bar.")]
        public float barTopFraction = 0.12f;

        [Tooltip("Maximum crafting or repair entries shown in one row before the list starts another row.")]
        public int craftEntriesPerRow = 7;

        [Tooltip("Font size of repair entry names in the crafting list.")]
        public int repairTitleFontSize = 15;

        [Tooltip("Font size of the Workbench label in the world.")]
        public int workbenchLabelFontSize = 32;

[Tooltip("Gap between the top of the workbench and its label, in tiles.")]
        public float workbenchLabelGap = 0.1f;

        [Tooltip("Character size of the Workbench label in the world.")]
        public float workbenchLabelSize = 0.12f;

        [Tooltip("Length in tiles of a tool dropped on the ground from a campfire slot.")]
        public float droppedToolLengthTiles = 0.65f;
    }

    public SurvivalGroup survival = new SurvivalGroup();
    public ConsumablesGroup consumables = new ConsumablesGroup();
    public CombatGroup combat = new CombatGroup();
    public MovementGroup movement = new MovementGroup();
    public GatheringGroup gathering = new GatheringGroup();
    public FireGroup fire = new FireGroup();
    public CraftingGroup crafting = new CraftingGroup();
    public TimeGroup time = new TimeGroup();
    public DurabilityGroup durability = new DurabilityGroup();
    // Proposed values for later cards. Nothing reads this group yet.
    public FutureGroup future = new FutureGroup();

    static YardTuning current;

    // The tuning table. Loads Resources/YardTuning once; falls back to the defaults above.
    public static YardTuning Current
    {
        get
        {
            if (current != null) return current;
            current = Resources.Load<YardTuning>("YardTuning");
            if (current == null)
            {
                Debug.LogWarning("YardTuning asset not found in Resources. Using the built-in default values.");
                current = CreateInstance<YardTuning>();
            }
            return current;
        }
    }
}
