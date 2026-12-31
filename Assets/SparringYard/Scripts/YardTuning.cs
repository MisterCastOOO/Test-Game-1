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
    public class SaveGroup
    {
        // Real-time seconds between automatic saves while playing. Set to 0 to turn off timed autosaves.
        [Tooltip("Real-time seconds between automatic saves while playing (0 disables timed autosave).")]
        public float autosaveSeconds = 60f;
    }

    [System.Serializable]
    public class WorldGroup
    {
        // Width and height of each streamed world chunk, in tiles (32 matches the original yard).
        [Tooltip("Width and height of each streamed world chunk, in tiles. 32 matches the original yard.")]
        public int chunkSizeTiles = 32;

        // How many chunks out from the player's chunk stay loaded (1 means a 3x3 grid of chunks).
        [Tooltip("Chunks kept loaded around the player's chunk. 1 keeps a 3x3 grid; widens automatically if the camera needs more.")]
        public int loadRadiusChunks = 1;

        // Distance in chunks at which loaded chunks unload after saving their changes (at least loadRadiusChunks + 1).
        [Tooltip("Distance in chunks at which far chunks unload after saving their changes. 2 unloads chunks 2 or more away.")]
        public int unloadDistanceChunks = 2;

        // Maximum scatter objects spawned per frame when streaming a new chunk in, to prevent stutters.
        [Tooltip("Max scatter objects spawned per frame when streaming chunks in. Lower is smoother; higher fills faster.")]
        public int spawnsPerFrame = 24;

        // Legacy fixed seed used to test the original forest. New Games roll their own seed; old saves without a seed use 41.
        [Tooltip("Legacy fixed seed used to test the original forest. New Games roll their own seed; old saves without a seed use 41.")]
        public int worldSeed = 41;
    }

    [System.Serializable]
    public class BiomeGroup
    {
        [Tooltip("Approximate size of biome patches, in tiles. Smaller values make biomes change more often.")]
        public float biomeSizeTiles = 36f;
        [Tooltip("Elevation below this value becomes ponds and lakes. Higher values create more water.")]
        public float waterLevel = 0.28f;
        [Tooltip("Elevation above this value becomes hills and rocky ground.")]
        public float hillLevel = 0.69f;
        [Tooltip("Dry forest radius around the starting chest and dummy, in tiles.")]
        public float startingAreaRadiusTiles = 7f;
        [Tooltip("Distance over which the starting forest blends into the surrounding biomes, in tiles.")]
        public float startingBlendTiles = 10f;
        [Tooltip("Distance between the dry land routes that cross water, in tiles.")]
        public float landRouteSpacingTiles = 64f;
        [Tooltip("Width of each dry land route across water, in tiles.")]
        public float landRouteWidthTiles = 4f;

        [Tooltip("Deep woods tree density relative to normal forest.")]
        public float deepWoodsTrees = 2.2f;
        [Tooltip("Plains tree density relative to normal forest.")]
        public float plainsTrees = 0.08f;
        [Tooltip("Hills tree density relative to normal forest.")]
        public float hillsTrees = 0.25f;
        [Tooltip("Hills boulder, stone and flint density relative to normal forest.")]
        public float hillsRocks = 3f;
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
    public SaveGroup save = new SaveGroup();
    public WorldGroup world = new WorldGroup();
    public BiomeGroup biomes = new BiomeGroup();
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
