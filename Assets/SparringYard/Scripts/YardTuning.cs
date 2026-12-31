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
    public class WeaponsGroup
    {
        // Each weapon type attacks differently. Distances are in tiles.
        [Tooltip("Baseline hit circle radius, in tiles. Used by punches, the pickaxe, and an axe chopping a tree. The current swing uses 0.7.")]
        public float baselineHitRadiusTiles = 0.7f;

        [Tooltip("Baseline hit circle center, in tiles ahead of the player. Used by punches, the pickaxe, and an axe chopping a tree. The current swing uses 0.9.")]
        public float baselineHitAheadTiles = 0.9f;

        [Tooltip("Sword damage per hit. The proposal keeps the baseline 20.")]
        public int swordDamage = 20;

        [Tooltip("Real seconds one sword attack lasts. The proposal keeps the baseline 0.48.")]
        public float swordAttackSeconds = 0.48f;

        [Tooltip("Real seconds after a sword attack starts before the hit lands. The proposal keeps 0.28.")]
        public float swordHitContactSeconds = 0.28f;

        [Tooltip("Sword hit circle radius, in tiles.")]
        public float swordHitRadiusTiles = 0.7f;

        [Tooltip("Sword hit circle center, in tiles ahead of the player.")]
        public float swordHitAheadTiles = 0.9f;

        [Tooltip("Axe or mace damage per hit in combat. Slow but hard.")]
        public int axeMaceDamage = 32;

        [Tooltip("Real seconds one axe or mace combat attack lasts. An axe swing aimed at a tree it can chop keeps the baseline attack length instead.")]
        public float axeMaceAttackSeconds = 0.8f;

        [Tooltip("Real seconds after an axe or mace combat attack starts before the hit lands.")]
        public float axeMaceHitContactSeconds = 0.48f;

        [Tooltip("Axe or mace hit circle radius, in tiles.")]
        public float axeMaceHitRadiusTiles = 0.7f;

        [Tooltip("Axe or mace hit circle center, in tiles ahead of the player.")]
        public float axeMaceHitAheadTiles = 0.9f;

        [Tooltip("Dagger damage per hit. Fast and short.")]
        public int daggerDamage = 10;

        [Tooltip("Real seconds one dagger attack lasts.")]
        public float daggerAttackSeconds = 0.28f;

        [Tooltip("Real seconds after a dagger attack starts before the hit lands.")]
        public float daggerHitContactSeconds = 0.15f;

        [Tooltip("Dagger hit circle radius, in tiles.")]
        public float daggerHitRadiusTiles = 0.45f;

        [Tooltip("Dagger hit circle center, in tiles ahead of the player.")]
        public float daggerHitAheadTiles = 0.55f;

        [Tooltip("Spear damage per hit.")]
        public int spearDamage = 18;

        [Tooltip("Real seconds one spear thrust lasts.")]
        public float spearAttackSeconds = 0.56f;

        [Tooltip("Real seconds after a spear thrust starts before the hit lands.")]
        public float spearHitContactSeconds = 0.32f;

        [Tooltip("How far the spear thrust reaches ahead of the player, in tiles.")]
        public float spearReachTiles = 2.6f;

        [Tooltip("Half-width of the narrow spear thrust, in tiles. 0.3 means the thrust is 0.6 tiles wide.")]
        public float spearHalfWidthTiles = 0.3f;

        [Tooltip("Weapon skill XP for one swing that hits a living enemy or animal. The practice dummy, misses and gathering give none.")]
        public int weaponSkillXpPerHit = 10;

        [Tooltip("Level every weapon skill starts at.")]
        public int weaponSkillStartLevel = 0;

        [Tooltip("Highest weapon skill level.")]
        public int weaponSkillMaxLevel = 10;

        [Tooltip("XP to go from level 0 to level 1. The next level needs this times (current level + 1), matching the skill XP card.")]
        public int weaponSkillXpForFirstLevel = 100;

        [Tooltip("Percent more damage per weapon skill level, for that weapon type only.")]
        public float weaponSkillDamagePercentPerLevel = 5f;

        [Tooltip("Real seconds the weapon skill level-up message stays on screen.")]
        public float weaponSkillMessageSeconds = 3f;

        [Tooltip("Twigs needed to craft a dagger.")]
        public int daggerTwigs = 1;

        [Tooltip("Flint needed to craft a dagger.")]
        public int daggerFlint = 1;

        [Tooltip("Thatch needed to craft a dagger.")]
        public int daggerThatch = 1;

        [Tooltip("Twigs needed to craft a spear.")]
        public int spearTwigs = 3;

        [Tooltip("Flint needed to craft a spear.")]
        public int spearFlint = 1;

        [Tooltip("Thatch needed to craft a spear.")]
        public int spearThatch = 1;

        [Tooltip("NOT USED YET. Proposed dagger weight in kg, for when carry weight is combined with this branch.")]
        public float daggerWeightKg = 0.5f;

        [Tooltip("NOT USED YET. Proposed mace weight in kg, for when carry weight is combined with this branch.")]
        public float maceWeightKg = 3f;

        [Tooltip("NOT USED YET. Proposed spear weight in kg, for when carry weight is combined with this branch.")]
        public float spearWeightKg = 2f;

        [Tooltip("NOT USED YET. Proposed sword weight in kg, for when carry weight is combined with this branch.")]
        public float swordWeightKg = 2f;

        [Tooltip("NOT USED YET. Proposed axe weight in kg, for when carry weight is combined with this branch.")]
        public float axeWeightKg = 2f;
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

    public SurvivalGroup survival = new SurvivalGroup();
    public ConsumablesGroup consumables = new ConsumablesGroup();
    public CombatGroup combat = new CombatGroup();
    public MovementGroup movement = new MovementGroup();
    public GatheringGroup gathering = new GatheringGroup();
    public FireGroup fire = new FireGroup();
    public CraftingGroup crafting = new CraftingGroup();
    public TimeGroup time = new TimeGroup();
    public WeaponsGroup weapons = new WeaponsGroup();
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
