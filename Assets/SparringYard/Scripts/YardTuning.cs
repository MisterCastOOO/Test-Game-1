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

        // Drinks a full water skin holds. Each drink restores Water Skin Thirst.
        [Tooltip("Drinks a full water skin holds. Each drink restores Water Skin Thirst. The skin stays in the pack when empty.")]
        public int waterSkinDrinks = 2;

        // How close, in tiles from the water's edge, the player must stand to refill a water skin.
        [Tooltip("How close, in tiles from the water's edge, the player must stand to right-click natural water and refill a water skin.")]
        public float waterRefillRangeTiles = 1.3f;
    }

    [System.Serializable]
    public class CombatGroup
    {
        // Damage of one swing. Punches, axe swings, and pickaxe swings all use this.
        [Tooltip("Damage of one swing. Punches, axe swings, and pickaxe swings all use this.")]
        public int swingDamage = 20;

        // Seconds one attack animation lasts. The player cannot move during it.
        [Tooltip("Real seconds one attack lasts. The player cannot move during it. All six punch and tool-swing frames are spread evenly across this time: 0.48 seconds is 12.5 frames per second.")]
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

        // Idle animation frames per real second.
        [Tooltip("Idle breathing animation frames per real second. About 7.14 means 140 milliseconds per frame; the 4-frame loop takes 0.56 seconds.")]
        public float idleAnimationFps = 7.142857f;

        // Walking animation frames per real second.
        [Tooltip("Walking animation frames per real second. The peasant's 6-frame walk loops every 0.6 seconds at 10.")]
        public float walkAnimationFps = 10f;

        // Running animation frames per real second.
        [Tooltip("Running animation frames per real second. At 12.5, each frame lasts 80 milliseconds and the 8-frame peasant run loops every 0.64 seconds.")]
        public float runAnimationFps = 12.5f;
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

        // Sticks needed to craft a crude axe.
        [Tooltip("Sticks needed to craft a crude axe.")]
        public int crudeAxeSticks = 2;

        // Stones needed to craft a crude axe.
        [Tooltip("Stones needed to craft a crude axe.")]
        public int crudeAxeStones = 2;

        // Thatch needed to craft a crude axe.
        [Tooltip("Thatch needed to craft a crude axe.")]
        public int crudeAxeThatch = 1;

        // Sticks needed to craft a crude pickaxe.
        [Tooltip("Sticks needed to craft a crude pickaxe.")]
        public int crudePickaxeSticks = 2;

        // Stones needed to craft a crude pickaxe.
        [Tooltip("Stones needed to craft a crude pickaxe.")]
        public int crudePickaxeStones = 3;

        // Thatch needed to craft a crude pickaxe.
        [Tooltip("Thatch needed to craft a crude pickaxe.")]
        public int crudePickaxeThatch = 1;

        // Logs used by one craft of sticks.
        [Tooltip("Logs used by one craft of sticks.")]
        public int sticksCraftingLogs = 1;

        // Sticks made by one craft of sticks from logs.
        [Tooltip("Sticks made by one craft of sticks from logs.")]
        public int sticksPerLogCraft = 2;

        // Sticks collected from one branch lying on the ground.
        [Tooltip("Sticks collected from one branch lying on the ground.")]
        public int branchSticks = 1;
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
    public class SleepGroup
    {
        [Tooltip("Max sleep (full bar). Sleep runs from 0 to this value.")]
        public int maxSleep = 100;

        [Tooltip("Sleep at the start of a new game.")]
        public int startSleep = 100;

        [Tooltip("Sleep lost per game hour while awake. 5 means a full bar lasts 20 game hours.")]
        public float sleepDrainPerHour = 5f;

        [Tooltip("Sleep restored per game hour while asleep, up to max sleep.")]
        public float sleepRestorePerHour = 15f;

        [Tooltip("Health restored per game hour slept.")]
        public float healthPerHourSlept = 2f;

        [Tooltip("Hour night starts (20 means 20:00). Sleep is offered from this hour.")]
        public float nightStartHour = 20f;

        [Tooltip("Hour night ends (5 means 05:00). Sleep is offered before this hour.")]
        public float nightEndHour = 5f;

        [Tooltip("Hour the player wakes up after sleeping (6 means 06:00).")]
        public float wakeHour = 6f;

        [Tooltip("Sleep at or below this value: the player is exhausted and moves slower.")]
        public float exhaustedThreshold = 10f;

        [Tooltip("How much slower an exhausted player moves. 0.15 means 15% slower.")]
        public float exhaustedSlowFraction = 0.15f;

        [Tooltip("How far from a lit campfire the player can be and still sleep, in tiles.")]
        public float sleepRangeTiles = 1.35f;

        [Tooltip("Real seconds the sleep fade takes, fade out and fade in together.")]
        public float fadeSeconds = 1.2f;
    }

    [System.Serializable]
    public class SkillsGroup
    {
        // Level every skill starts at in a new game.
        [Tooltip("Level every skill starts at in a new game.")]
        public int startingLevel = 0;

        // Highest level a skill can reach. At this level the bar stays full.
        [Tooltip("Highest level a skill can reach. At this level the bar stays full.")]
        public int maxLevel = 10;

        // XP awarded for each successful chop, mining hit, combat swing that lands, or completed cooked item.
        [Tooltip("XP awarded for each successful chop, mining hit, combat swing that lands, or completed cooked item.")]
        public int xpPerAction = 10;

        // XP needed to go from level 0 to level 1. Each later level needs this number multiplied by (current level + 1). Lower this to level up faster.
        [Tooltip("XP needed to go from level 0 to level 1. Each later level needs this number multiplied by (current level + 1). Lower this to level up faster.")]
        public int xpForFirstLevel = 100;

        // Percent each level improves a skill: faster axe and pickaxe swings, more combat damage, and faster cooking. 5 means 5% per level.
        [Tooltip("Percent each level improves a skill: faster axe and pickaxe swings, more combat damage, and faster cooking. 5 means 5% per level.")]
        public float bonusPercentPerLevel = 5f;

        // Real seconds a level-up message stays on screen.
        [Tooltip("Real seconds a level-up message stays on screen.")]
        public float levelUpMessageSeconds = 3f;
    }

    [System.Serializable]
    public class DeathGroup
    {
        // Health the player wakes up with after dying.
        [Tooltip("Health the player wakes up with after dying. Proposal: 50.")]
        public int respawnHealth = 50;

        // Thirst the player wakes up with after dying.
        [Tooltip("Thirst the player wakes up with after dying. Proposal: 50.")]
        public int respawnThirst = 50;

        // Hunger the player wakes up with after dying.
        [Tooltip("Hunger the player wakes up with after dying. Proposal: 50.")]
        public int respawnHunger = 50;

        // Game hours the clock moves forward when the player dies.
        [Tooltip("Game hours the clock moves forward when the player dies. Proposal: 6.")]
        public float respawnSkipHours = 6f;

        // Share of the occupied 5x4 pack slots dropped on death (rounded down).
        [Tooltip("Share of the occupied slots in the 5x4 pack that drop on death, rounded down. 0.5 means half. Hotbar slots are never dropped. Proposal: 0.5.")]
        public float packDropShare = 0.5f;

        // Game days a death bag stays before it disappears.
        [Tooltip("Game days a death bag stays on the ground before it disappears. Proposal: 3.")]
        public float bagLifetimeDays = 3f;

        // Real seconds for the screen to fade to black when the player dies.
        [Tooltip("Real seconds for the screen to fade to black when the player dies.")]
        public float fadeOutSeconds = 1.2f;

        // Real seconds the black screen with "You died" stays before fading back in.
        [Tooltip("Real seconds the black screen with 'You died' stays before fading back in.")]
        public float deadMessageSeconds = 1.5f;

        // Real seconds to fade back in after respawning.
        [Tooltip("Real seconds to fade back in after respawning.")]
        public float fadeInSeconds = 1.2f;
    }

    [System.Serializable]
    public class DebugGroup
    {
        // TESTING ONLY. Turn off before moving this branch to main-test.
        [Tooltip("TESTING ONLY. Spawns one skeleton near the player when the yard starts, which walks over and attacks. Turn off before moving to main-test. Normal skeleton spawning stays disabled.")]
        public bool debugSpawnTestSkeleton = false;
    }

    [System.Serializable]
    public class CookingGroup
    {
        // Hunger restored by one raw meat.
        [Tooltip("Hunger restored by one raw meat.")]
        public int rawMeatHunger = 15;

        // Hunger restored by one cooked meat.
        [Tooltip("Hunger restored by one cooked meat.")]
        public int cookedMeatHunger = 45;

        // Hunger restored by one handful of raw berries.
        [Tooltip("Hunger restored by one handful of raw berries.")]
        public int berriesHunger = 8;

        // Hunger restored by one handful of dried berries.
        [Tooltip("Hunger restored by one handful of dried berries.")]
        public int driedBerriesHunger = 12;

        // Game minutes for one raw meat to become cooked meat in a lit campfire.
        [Tooltip("Game minutes for one raw meat to become cooked meat in a lit campfire.")]
        public float meatCookMinutes = 20f;

        // Game minutes for one handful of berries to become dried berries in a lit campfire.
        [Tooltip("Game minutes for one handful of berries to become dried berries in a lit campfire.")]
        public float berriesCookMinutes = 10f;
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
        public float daggerHitRadiusTiles = 0.6f;

        [Tooltip("Dagger hit circle center, in tiles ahead of the player.")]
        public float daggerHitAheadTiles = 0.8f;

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

        // Squared distance below which the cursor or attacker is treated as being on top of the player.
        [Tooltip("Squared distance below which the cursor or attacker is treated as being on top of the player.")]
        public float directionDeadZone = 0.0001f;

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
    }

    [System.Serializable]
    public class CarryWeightGroup
    {
        [Tooltip("Carry limit in kg. At or below this the player moves normally; above it the player is overloaded.")]
        public float carryLimitKg = 40.0f;
        [Tooltip("Far-over limit in kg. Above this the player slows down more and cannot run. At exactly this weight the first overload level still applies.")]
        public float farOverLimitKg = 60.0f;
        [Tooltip("Fraction by which movement slows when overloaded. 0.2 means 20% slower. Applies to walking and running.")]
        public float overloadSlowdown = 0.2f;
        [Tooltip("Fraction by which movement slows when far over the limit. 0.4 means 40% slower. The player cannot run at this level.")]
        public float farOverSlowdown = 0.4f;
        [Tooltip("Default weight in kg per unit for any item that has no weight of its own here.")]
        public float defaultItemKg = 0.5f;
        [Tooltip("Default weight in kg per unit for a food item that has no weight of its own here.")]
        public float defaultFoodKg = 0.2f;
        [Tooltip("Default weight in kg per unit for a weapon or weapon-type tool that has no weight of its own here.")]
        public float defaultWeaponKg = 2.0f;
        [Tooltip("Default weight in kg per unit for an armor item that has no weight of its own here.")]
        public float defaultArmorKg = 3.0f;
        [Tooltip("Weight in kg of one unit: Log.")]
        public float logKg = 3.0f;
        [Tooltip("Weight in kg of one unit: Stone.")]
        public float stoneKg = 1.5f;
        [Tooltip("Weight in kg of one unit: Mail armor.")]
        public float mailKg = 6.0f;
        [Tooltip("Weight in kg of one unit: Sword.")]
        public float swordKg = 2.0f;
        [Tooltip("Weight in kg of one unit: Axe.")]
        public float axeKg = 2.0f;
        [Tooltip("Weight in kg of one unit: Pickaxe.")]
        public float pickKg = 2.5f;
        [Tooltip("Weight in kg of one unit: Campfire.")]
        public float campKg = 3.0f;
        [Tooltip("Weight in kg of one unit: Water skin.")]
        public float skinKg = 0.5f;
        [Tooltip("Weight in kg of one unit: Bread.")]
        public float breadKg = 0.2f;
        [Tooltip("Weight in kg of one unit: Health potion.")]
        public float tonicKg = 0.3f;
        [Tooltip("Weight in kg of one unit: Thatch.")]
        public float thatchKg = 0.1f;
        [Tooltip("Weight in kg of one unit: Twig.")]
        public float twigKg = 0.1f;
        [Tooltip("Weight in kg of one unit: Flint.")]
        public float flintKg = 0.1f;
        [Tooltip("Weight in kg of one unit: Fire starter.")]
        public float starterKg = 0.3f;
        [Tooltip("Weight in kg of one unit: Coin, for when coins are added to the game.")]
        public float coinKg = 0.01f;

        // Weight of one unit. Items without their own weight use the default for their kind.
        public float WeightOf(string id, string kind)
        {
            float kg;
            switch (id)
            {
                case "log": kg = logKg; break;
                case "stone": kg = stoneKg; break;
                case "mail": kg = mailKg; break;
                case "sword": kg = YardTuning.Current.weapons.swordWeightKg; break;
                case "axe":
                case "crudeAxe": kg = YardTuning.Current.weapons.axeWeightKg; break;
                case "dagger": kg = YardTuning.Current.weapons.daggerWeightKg; break;
                case "mace": kg = YardTuning.Current.weapons.maceWeightKg; break;
                case "spear": kg = YardTuning.Current.weapons.spearWeightKg; break;
                case "pick": kg = pickKg; break;
                case "camp": kg = campKg; break;
                case "skin": kg = skinKg; break;
                case "bread": kg = breadKg; break;
                case "tonic": kg = tonicKg; break;
                case "thatch": kg = thatchKg; break;
                case "twig": kg = twigKg; break;
                case "flint": kg = flintKg; break;
                case "starter": kg = starterKg; break;
                case "coin": kg = coinKg; break;
                default:
                    if (kind == "food") kg = defaultFoodKg;
                    else if (kind == "weapon") kg = defaultWeaponKg;
                    else if (kind == "armor") kg = defaultArmorKg;
                    else kg = defaultItemKg;
                    break;
            }
            return kg > 0f ? kg : 0f;
        }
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

    [System.Serializable]
    public class SkillBooksGroup
    {
        [Tooltip("TEST SUPPLY. On: the starting chest always holds every skill book and the materials for its recipes. Off: the starting chest rolls once for a random book. Turn off for normal play.")]
        public bool testSupply = true;

        [Tooltip("TEST SUPPLY. Copies of each skill book in the starting chest. The second copy is for testing that reading a duplicate keeps the book.")]
        public int testBooksPerRecipe = 2;

        [Tooltip("TEST SUPPLY. Leather placed in the starting chest.")]
        public int testLeather = 3;

        [Tooltip("TEST SUPPLY. Bowstrings placed in the starting chest.")]
        public int testBowstrings = 1;

        [Tooltip("TEST SUPPLY. Logs placed in the starting chest.")]
        public int testLogs = 1;

        [Tooltip("Chance, in percent, that a newly generated loot chest contains one random skill book.")]
        public float lootChestChancePercent = 20f;

        [Tooltip("Bread needed to craft a hearty campfire meal (provisional).")]
        public int heartyMealBread = 1;

        [Tooltip("Hunger restored by eating one hearty campfire meal. Should be more than other meals.")]
        public int heartyMealHunger = 80;

        [Tooltip("How close to a lit campfire the player must stand to craft a hearty campfire meal, in tiles.")]
        public float campfireCookingRangeTiles = 2f;

        [Tooltip("Leather needed to craft leather armor (provisional).")]
        public int leatherArmorLeather = 3;

        [Tooltip("Logs needed to craft a bow (provisional).")]
        public int bowLogs = 1;

        [Tooltip("Bowstrings needed to craft a bow (provisional).")]
        public int bowStrings = 1;

        [Tooltip("Real seconds a recipe message stays on screen.")]
        public float messageSeconds = 3f;
    }


    [System.Serializable]
    public class GridInventoryGroup
    {
        [Tooltip("Interior width and height of one inventory cell in pixels (locked with Picasso at 48).")]
        public int cellSize = 48;

        [Tooltip("Border thickness around each cell interior in pixels (1 px per side).")]
        public int cellBorder = 1;

        [Tooltip("Gutter spacing between neighboring cells in pixels (2 px -> 52 px pitch).")]
        public int cellGutter = 2;

        [Tooltip("Columns in the player's pack grid.")]
        public int packCols = 10;

        [Tooltip("Rows in the player's pack grid.")]
        public int packRows = 8;

        [Tooltip("Columns in a chest grid.")]
        public int chestCols = 10;

        [Tooltip("Rows in a chest grid.")]
        public int chestRows = 7;

        [Header("Inventory Window Art")]
        [Tooltip("Inventory window width in pixels (mockup: 960).")]
        public float windowWidth = 960f;
        [Tooltip("Inventory window height in pixels (mockup: 730).")]
        public float windowHeight = 730f;
        [Tooltip("Window frame nine-slice border in pixels.")]
        public float windowBorder = 24f;
        [Tooltip("Gap between the frame border and the window contents in pixels.")]
        public float contentInset = 14f;
        [Tooltip("Top margin of the inventory window, leaving room for the always-visible hotbar above it.")]
        public float windowTop = 84f;
        [Tooltip("Left margin of the inventory window, leaving room for a chest to open beside it.")]
        public float windowLeft = 24f;
        [Tooltip("Equipment slot column width in pixels.")]
        public float equipColumn = 100f;
        [Tooltip("Gap between equipment columns and rows in pixels.")]
        public float equipGap = 8f;
        [Tooltip("Gap between the equipment panel and the backpack grid in pixels.")]
        public float equipToPackGap = 22f;
        [Tooltip("Header plate width in pixels.")]
        public float headerWidth = 260f;
        [Tooltip("Header plate height in pixels.")]
        public float headerHeight = 30f;
        [Tooltip("Close button size in pixels.")]
        public float closeButtonSize = 22f;
        [Tooltip("Stack-count digit sprite width in pixels.")]
        public float digitWidth = 7f;
        [Tooltip("Stack-count digit sprite height in pixels.")]
        public float digitHeight = 9f;
        [Tooltip("Horizontal advance per stack-count digit in pixels.")]
        public float digitAdvance = 6f;
        [Tooltip("Weight bar height in pixels.")]
        public float weightBarHeight = 16f;
        [Tooltip("Recipe columns shown in the crafting area inside the inventory window.")]
        public int craftColumns = 3;
        [Tooltip("Height of one crafting recipe row in pixels.")]
        public float craftRowHeight = 30f;

        [Tooltip("Maximum count per stack for stackable items.")]
        public int stackLimit = 99;

        [Tooltip("Hotbar slot size in pixels.")]
        public int hotbarSlotSize = 48;

        [Tooltip("Gap between hotbar slots in pixels.")]
        public int hotbarGap = 4;

        [Header("Equipment Slot Sizes (in cells)")]
        public int headSlotCols = 2;
        public int headSlotRows = 2;
        public int chestSlotCols = 2;
        public int chestSlotRows = 2;
        public int handsSlotCols = 2;
        public int handsSlotRows = 2;
        public int legsSlotCols = 2;
        public int legsSlotRows = 2;
        public int feetSlotCols = 2;
        public int feetSlotRows = 2;
        public int mainHandSlotCols = 2;
        public int mainHandSlotRows = 2;
        public int offHandSlotCols = 2;
        public int offHandSlotRows = 2;
        public int jewelrySlotCols = 1;
        public int jewelrySlotRows = 1;

        [Header("Placeholder Colors")]
        public Color cellColor = new Color(0.16f, 0.17f, 0.15f, 1f);
        public Color cellBorderColor = new Color(0.30f, 0.32f, 0.27f, 1f);
        public Color itemFillColor = new Color(0.24f, 0.26f, 0.22f, 0.92f);
        public Color itemHoverColor = new Color(0.32f, 0.35f, 0.28f, 0.95f);
        public Color validHighlightColor = new Color(0.22f, 0.58f, 0.26f, 0.65f);
        public Color invalidHighlightColor = new Color(0.68f, 0.20f, 0.18f, 0.65f);

        public int CellPitch
        {
            get { return Mathf.Max(8, cellSize) + Mathf.Max(0, cellBorder) * 2 + Mathf.Max(0, cellGutter); }
        }

        public int ItemPixelWidth(int w)
        {
            int p = CellPitch;
            int c = Mathf.Max(8, cellSize);
            return Mathf.Max(c, p * Mathf.Max(1, w) - (p - c));
        }

        public int ItemPixelHeight(int h)
        {
            int p = CellPitch;
            int c = Mathf.Max(8, cellSize);
            return Mathf.Max(c, p * Mathf.Max(1, h) - (p - c));
        }
    }

    public SurvivalGroup survival = new SurvivalGroup();
    public ConsumablesGroup consumables = new ConsumablesGroup();
    public CombatGroup combat = new CombatGroup();
    public MovementGroup movement = new MovementGroup();
    public CarryWeightGroup carryWeight = new CarryWeightGroup();
    public GatheringGroup gathering = new GatheringGroup();
    public FireGroup fire = new FireGroup();
    public CraftingGroup crafting = new CraftingGroup();
    public TimeGroup time = new TimeGroup();
    public SaveGroup save = new SaveGroup();
    public WorldGroup world = new WorldGroup();
    public BiomeGroup biomes = new BiomeGroup();
    public SleepGroup sleep = new SleepGroup();
    public SkillsGroup skills = new SkillsGroup();
    public DeathGroup death = new DeathGroup();
    public DebugGroup debug = new DebugGroup();
    public CookingGroup cooking = new CookingGroup();
    public DurabilityGroup durability = new DurabilityGroup();
    public WeaponsGroup weapons = new WeaponsGroup();
    public SkillBooksGroup skillBooks = new SkillBooksGroup();
    // Proposed values for later cards. Nothing reads this group yet.
    public FutureGroup future = new FutureGroup();

    public StaminaGroup stamina = new StaminaGroup();

    public DefenseGroup defense = new DefenseGroup();

    public GridInventoryGroup gridInventory = new GridInventoryGroup();
    public EnemyBehaviorsGroup enemyBehaviors = new EnemyBehaviorsGroup();

    public LootBodiesGroup lootBodies = new LootBodiesGroup();

    [System.Serializable]
    public class EnemyBehaviorsGroup
    {
        // Reusable enemy and animal behaviors (card/enemy-behaviors). Distances are in tiles.
        [Tooltip("How close an enemy must be to hit the player, in tiles.")]
        public float attackReachTiles = 1.3f;

        [Tooltip("Real seconds between an enemy's attacks.")]
        public float attackCooldownSeconds = 1f;

        [Tooltip("Chase: how far away a chaser notices the player, in tiles. Sneaking shortens this.")]
        public float chaseDetectionTiles = 6f;

        [Tooltip("Chase: a chaser gives up when the player gets farther than this, in tiles.")]
        public float chaseGiveUpTiles = 10f;

        [Tooltip("Chase: chase speed, in tiles per second.")]
        public float chaseSpeedTilesPerSecond = 1.6f;

        [Tooltip("Chase: damage of one hit on the player.")]
        public int chaseDamage = 8;

        [Tooltip("Flee: how close the player can get before the fleer runs away, in tiles. Sneaking shortens this.")]
        public float fleeDetectionTiles = 5f;

        [Tooltip("Flee: run-away speed, in tiles per second.")]
        public float fleeSpeedTilesPerSecond = 2.4f;

        [Tooltip("Flee: seconds a fleer keeps running after being hit, even if the player is not close.")]
        public float fleeAfterHitSeconds = 3f;

        [Tooltip("Guard: a guard chases a player who comes within this distance of its post, in tiles. Sneaking shortens this.")]
        public float guardRadiusTiles = 4f;

        [Tooltip("Guard: an engaged guard gives up when the player is farther than this from the post, in tiles.")]
        public float guardGiveUpTiles = 6f;

        [Tooltip("Guard: a guard never goes farther than this from its post, in tiles.")]
        public float guardLeashTiles = 7f;

        [Tooltip("Guard: chase speed, in tiles per second.")]
        public float guardSpeedTilesPerSecond = 1.8f;

        [Tooltip("Guard: speed when walking back to its post, in tiles per second.")]
        public float guardReturnSpeedTilesPerSecond = 1.2f;

        [Tooltip("Guard: damage of one hit on the player.")]
        public int guardDamage = 10;

        [Tooltip("DEBUG ONLY. Shows the debug hint and lets the debug key spawn test enemies. Turn off before moving to main.")]
        public bool debugSpawnKeyEnabled = true;

        [Tooltip("DEBUG ONLY. Key that spawns one test chaser, fleer and guard near the player, or removes them if they are already there.")]
        public KeyCode debugSpawnKey = KeyCode.F8;

        [Tooltip("DEBUG ONLY. How far from the player the test enemies appear, in tiles.")]
        public float debugSpawnDistanceTiles = 5f;

        [Tooltip("DEBUG ONLY. Health of each test enemy.")]
        public int debugActorHealth = 40;

        [Tooltip("DEBUG ONLY. Size of each test enemy placeholder square, in tiles.")]
        public float debugActorSizeTiles = 0.7f;
    }

    [System.Serializable]
    public class LootBodiesGroup
    {
        // Looting enemy bodies (card/loot-bodies).
        [Tooltip("Columns in a body loot grid.")]
        public int bodyCols = 5;

        [Tooltip("Rows in a body loot grid.")]
        public int bodyRows = 4;

        [Tooltip("How close the player must be to loot a body, in tiles.")]
        public float openRangeTiles = 1.4f;

        [Tooltip("Items on a skeleton body, comma separated item ids.")]
        public string skeletonLootIds = "flint,stone";

        [Tooltip("Counts for the skeleton body items, comma separated, in the same order.")]
        public string skeletonLootCounts = "1,2";

        [Tooltip("Items on a DEBUG chaser body, comma separated item ids.")]
        public string chaserLootIds = "flint";

        [Tooltip("Counts for the DEBUG chaser body items, comma separated.")]
        public string chaserLootCounts = "1";

        [Tooltip("Items on a DEBUG fleer body, comma separated item ids.")]
        public string fleerLootIds = "rawmeat";

        [Tooltip("Counts for the DEBUG fleer body items, comma separated.")]
        public string fleerLootCounts = "1";

        [Tooltip("Items on a DEBUG guard body, comma separated item ids.")]
        public string guardLootIds = "stone,stick";

        [Tooltip("Counts for the DEBUG guard body items, comma separated.")]
        public string guardLootCounts = "2,1";
    }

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
