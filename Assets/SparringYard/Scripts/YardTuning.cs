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
    public class StaminaGroup
    {
        [Tooltip("Base maximum stamina. A new game starts with full stamina.")]
        public float maxStamina = 100f;

        [Tooltip("Stamina drained per real second of actually running.")]
        public float runPerSecond = 8f;

        [Tooltip("Stamina used by one attack, including a swing that misses.")]
        public float attackCost = 8f;

        [Tooltip("Stamina used by one chopping or mining swing. Each swing is charged only once.")]
        public float chopCost = 6f;

        [Tooltip("Stamina restored per real second while walking or standing still.")]
        public float regenPerSecond = 15f;

        [Tooltip("Real seconds without running, attacking, or chopping before stamina starts to refill.")]
        public float regenDelaySeconds = 1f;

        [Tooltip("After reaching zero stamina, the player can run and swing again when stamina reaches this value.")]
        public float recoverAt = 20f;

        [Tooltip("Hunger (and later sleep) at or below this value applies the small penalty to maximum stamina.")]
        public float lowThreshold = 25f;

        [Tooltip("Hunger (and later sleep) at or below this value applies the large penalty to maximum stamina.")]
        public float severeThreshold = 10f;

        [Tooltip("Fraction of base maximum stamina lost when a need is at or below Low Threshold. 0.15 means 15 percent.")]
        public float lowPenalty = 0.15f;

        [Tooltip("Fraction of base maximum stamina lost when a need is at or below Severe Threshold. 0.30 means 30 percent.")]
        public float severePenalty = 0.3f;

        [Tooltip("Lowest allowed maximum stamina as a fraction of base maximum, after adding hunger and sleep penalties.")]
        public float minimumMaxFraction = 0.3f;
    }

    [System.Serializable]
    public class DefenseGroup
    {
        // Full angle in front of the player, in degrees, within which attacks can be blocked.
        [Tooltip("Full angle in front of the player, in degrees, within which attacks can be blocked.")]
        public float blockArcDegrees = 120.0f;

        // Movement speed while blocking, as a fraction of walking speed.
        [Tooltip("Movement speed while blocking, as a fraction of walking speed.")]
        public float blockMoveFraction = 0.5f;

        // Fraction of combat damage removed by blocking with a weapon. 0.6 removes 60 percent.
        [Tooltip("Fraction of combat damage removed by blocking with a weapon. 0.6 removes 60 percent.")]
        public float weaponDamageReduction = 0.6f;

        // Stamina used by each combat hit blocked with a weapon. Holding a block costs nothing.
        [Tooltip("Stamina used by each combat hit blocked with a weapon. Holding a block costs nothing.")]
        public float weaponBlockCost = 15.0f;

        // Fraction of combat damage removed by blocking with a shield. 0.85 removes 85 percent.
        [Tooltip("Fraction of combat damage removed by blocking with a shield. 0.85 removes 85 percent.")]
        public float shieldDamageReduction = 0.85f;

        // Stamina used by each combat hit blocked with a shield. Holding a block costs nothing.
        [Tooltip("Stamina used by each combat hit blocked with a shield. Holding a block costs nothing.")]
        public float shieldBlockCost = 10.0f;

        // Stamina needed and used for one dodge roll.
        [Tooltip("Stamina needed and used for one dodge roll.")]
        public float dodgeCost = 25.0f;

        // Distance of a dodge roll, in tiles.
        [Tooltip("Distance of a dodge roll, in tiles.")]
        public float dodgeTiles = 2.0f;

        // Real seconds a dodge roll lasts.
        [Tooltip("Real seconds a dodge roll lasts.")]
        public float dodgeSeconds = 0.3f;

        // Real seconds from the start of a dodge during which combat hits are ignored.
        [Tooltip("Real seconds from the start of a dodge during which combat hits are ignored.")]
        public float dodgeSafeSeconds = 0.25f;

        // Real seconds after a dodge roll ends before another dodge can start.
        [Tooltip("Real seconds after a dodge roll ends before another dodge can start.")]
        public float dodgeCooldownSeconds = 0.3f;

        // Maximum distance moved between collision checks during a dodge, in tiles. Smaller values prevent rolling through thin objects.
        [Tooltip("Maximum distance moved between collision checks during a dodge, in tiles. Smaller values prevent rolling through thin objects.")]
        public float dodgeCollisionStepTiles = 0.1f;

        // Squared distance below which the cursor or attacker is treated as being on top of the player.
        [Tooltip("Squared distance below which the cursor or attacker is treated as being on top of the player.")]
        public float directionDeadZone = 0.0001f;

        // Squared movement input above which the player is considered to be moving.
        [Tooltip("Squared movement input above which the player is considered to be moving.")]
        public float movementInputThreshold = 0.01f;

        // Squared correction above which a dodge is considered to have hit a solid object.
        [Tooltip("Squared correction above which a dodge is considered to have hit a solid object.")]
        public float collisionTolerance = 0.000001f;

        // Logs needed to craft a shield.
        [Tooltip("Logs needed to craft a shield.")]
        public int shieldLogs = 1;

        // Twigs needed to craft a shield.
        [Tooltip("Twigs needed to craft a shield.")]
        public int shieldTwigs = 2;

        // Thatch needed to craft a shield.
        [Tooltip("Thatch needed to craft a shield.")]
        public int shieldThatch = 2;

        // Placeholder color tint applied to the player while blocking.
        [Tooltip("Placeholder color tint applied to the player while blocking.")]
        public Color blockTint = new Color(0.62f, 0.8f, 1f, 1f);

        // Placeholder color tint applied to the player during a dodge roll.
        [Tooltip("Placeholder color tint applied to the player during a dodge roll.")]
        public Color dodgeTint = new Color(1f, 1f, 1f, 0.55f);
    }

    public SurvivalGroup survival = new SurvivalGroup();
    public ConsumablesGroup consumables = new ConsumablesGroup();
    public CombatGroup combat = new CombatGroup();
    public MovementGroup movement = new MovementGroup();
    public GatheringGroup gathering = new GatheringGroup();
    public FireGroup fire = new FireGroup();
    public CraftingGroup crafting = new CraftingGroup();
    public TimeGroup time = new TimeGroup();
    // Proposed values for later cards. Nothing reads this group yet.
    public FutureGroup future = new FutureGroup();

    public StaminaGroup stamina = new StaminaGroup();

    public DefenseGroup defense = new DefenseGroup();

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
