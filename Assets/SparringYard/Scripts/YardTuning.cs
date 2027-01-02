using UnityEngine;

// One tuning table for the survival, combat, gathering, fire, and time numbers.
// The asset lives at Assets/SparringYard/Resources/YardTuning.asset. Select it in the
// Project window to change a value in the Inspector. Hover a field name to read its tooltip.
// If the asset is missing, the game uses the defaults written in this file, which are the
// same numbers the game had before the table existed.
public enum YardSpawnArea { Forest, DeepWoods, Plains, Hills, Shore, Road, Castle, BanditGround, WildArea }
public enum YardSpawnCreature { Rabbit, Deer, Chaser, Fleer, Guard }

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
        [Tooltip("Health starts draining when thirst or hunger is at or below this percentage of its maximum.")]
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
        [Tooltip("Game minutes of fuel a new campfire gets from its own materials.")]
        public float startingFuelMinutes = 30f;

        // Game minutes one twig burns in a campfire.
        [Tooltip("Game minutes one twig burns in a campfire.")]
        public float twigBurnMinutes = 10f;

        // Game minutes one log burns in a campfire.
        [Tooltip("Game minutes one log burns in a campfire.")]
        public float logBurnMinutes = 60f;

        [Tooltip("Game minutes one piece of thatch burns in a campfire.")]
        public float thatchBurnMinutes = 5f;

        [Tooltip("Game minutes one stick burns in a campfire.")]
        public float stickBurnMinutes = 20f;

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

        // Logs needed to craft a workbench.
        [Tooltip("Logs needed to craft a workbench.")]
        public int workbenchLogs = 10;

        // Logs needed to craft a chest at a workbench.
        [Tooltip("Logs needed to craft a chest at a workbench.")]
        public int chestLogs = 8;

        // How close the player must stand to a workbench, in tiles, to unlock workbench recipes.
        [Tooltip("How close the player must stand to a workbench, in tiles, to unlock workbench recipes.")]
        public float workbenchStationRangeTiles = 4.0f;

        // How close the player must stand to a lit campfire, in tiles, to unlock campfire craft-list recipes.
        [Tooltip("How close the player must stand to a lit campfire, in tiles, to unlock campfire craft-list recipes.")]
        public float campfireStationRangeTiles = 4.0f;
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
    public class SeedMenuGroup
    {
        [Tooltip("Maximum number of characters in the New Game seed box.")]
        public int maxSeedLength = 40;
        [Tooltip("Key that opens and closes the pause menu, which shows the world seed.")]
        public KeyCode pauseKey = KeyCode.Escape;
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

        [Tooltip("World size: 32x32 chunks (default) or 64x64 chunks. Applies when a world is next loaded.")]
        public WorldSizeChoice worldSize = WorldSizeChoice.Chunks32x32;

        // Thickness of the ocean border outside the land, in tiles. Nothing loads beyond it.
        [Tooltip("Thickness of the ocean border outside the land, in tiles (minimum 4). Nothing loads or spawns beyond it.")]
        public float oceanBorderTiles = 24f;
    }

    [System.Serializable]
    public class MapGroup
    {
        // World map (M). Distances are in tiles.
        [Tooltip("How far around the player the map fog clears, in tiles.")]
        public float fogRevealRadiusTiles = 14f;

        [Tooltip("Size of one fog cell, in tiles. Smaller shows finer fog edges but saves more data.")]
        public float fogCellTiles = 2f;

        [Tooltip("Real seconds between fog updates while walking.")]
        public float fogUpdateSeconds = 0.2f;

        [Tooltip("Map terrain detail: tiles per map pixel. 2 means one pixel per 2x2 tiles.")]
        public float mapTilesPerPixel = 2f;

        [Tooltip("Largest map texture side, in pixels. Bigger worlds use fewer pixels per tile.")]
        public int mapMaxTextureSize = 1024;

        [Tooltip("Map terrain chunks built per frame when the map opens (spreads the work to avoid a hitch).")]
        public int mapChunksPerFrame = 6;

        [Tooltip("Without a world edge (old saves), extra fog cells shown around the explored area.")]
        public int exploredMarginCells = 6;

        [Tooltip("Size of the player arrow on the map, in UI pixels (1920x1080 reference).")]
        public float playerArrowSizePixels = 28f;

        [Tooltip("Size of revealed location icons on the map, in UI pixels (1920x1080 reference).")]
        public float markerSizePixels = 26f;

        [Tooltip("DEBUG F10: how far from the player the test location is revealed, in tiles.")]
        public float debugRevealDistanceTiles = 20f;

        [Tooltip("Drawing order of the map screen. Higher draws on top of other interface.")]
        public int mapCanvasOrder = 300;

        public Color grassColor = new Color(0.36f, 0.58f, 0.20f, 1f);
        public Color deepWaterColor = new Color(0.10f, 0.28f, 0.48f, 1f);
        public Color legacyGroundColor = new Color(0.36f, 0.58f, 0.20f, 1f);
        public Color fogColor = new Color(0.07f, 0.07f, 0.09f, 0.94f);
        public Color unbuiltColor = new Color(0.20f, 0.22f, 0.20f, 1f);
        public Color backgroundColor = new Color(0.05f, 0.04f, 0.03f, 0.96f);
        public Color borderColor = new Color(0.55f, 0.42f, 0.24f, 1f);
        public Color textColor = new Color(0.98f, 0.94f, 0.80f, 1f);
        public Color playerArrowColor = new Color(1f, 0.35f, 0.25f, 1f);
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

        [Tooltip("Health lost per game hour while exhausted (sleep at or below the exhausted threshold). 0 disables it.")]
        public float exhaustedHealthDrainPerHour = 1f;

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

        // DEBUG ONLY. Lets F6 jump to the world edge and F9 jump back to spawn, for testing the world border.
        [Tooltip("DEBUG ONLY. F6 jumps to the east, north, west or south edge of the world in turn; F9 jumps back to spawn. Turn off before release.")]
        public bool debugWorldEdgeTeleport = true;

        // DEBUG ONLY. F10 reveals a test location on the world map, to test RevealLocation icons on top of the fog.
        [Tooltip("DEBUG ONLY. F10 reveals a test location on the world map (M), shown as a marker even on fog. Turn off before release.")]
        public bool debugMapRevealLocation = true;

        [Tooltip("DEBUG ONLY. F9 starts or stops the autoplay bot. Turn off before release.")]
        public bool debugAutoplayBot = true;
    }

    [System.Serializable]
public class PickingGroup
    {
        [Tooltip("Real seconds one berry pick takes. A progress bar shows above the berry bush.")]
        public float pickSeconds = 3f;
    }

    [System.Serializable]
    public class BerriesGroup
    {
        // Share of bushes that are berry bushes (0.333 means about 1 in 3).
        [Tooltip("Share of bushes that are berry bushes. 0.333 means about 1 in 3.")]
        public float berryBushChance = 0.333f;

        // Fewest berries dropped by one pick of a berry bush.
        [Tooltip("Fewest berries dropped by one pick of a berry bush.")]
        public int berriesMin = 2;

        // Most berries dropped by one pick of a berry bush.
        [Tooltip("Most berries dropped by one pick of a berry bush.")]
        public int berriesMax = 3;

        // How many times a berry bush can be picked before it has to regrow.
        [Tooltip("How many times a berry bush can be picked before it has to regrow. A bare berry bush can still be broken.")]
        public int berryPicksPerGrowth = 1;

        // Game days until a picked berry bush grows berries again, counted from its pick.
        [Tooltip("Game days until a picked berry bush grows berries again, counted from its pick. 1 game day is 24 game hours.")]
        public float berryRegrowDays = 2f;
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
    public class WoundsGroup
    {
        [Tooltip("Legacy threshold, no longer used. Wound chance now scales with damage.")]
        public int heavyHitDamage = 10;

        [Tooltip("Legacy fixed chance, no longer used. Wound chance now scales with damage.")]
        public float woundChancePercent = 50f;

        [Tooltip("Hits of this damage or less have no chance to cause a wound.")]
        public float woundMinDamage = 4f;

        [Tooltip("A light hit, such as a wolf bite. The wound chance rises linearly from woundMinDamage to this damage.")]
        public float woundLightDamage = 8f;
        [Tooltip("Percent chance of a wound at woundLightDamage.")]
        public float woundLightChancePercent = 12f;

        [Tooltip("Hits of this damage or more use woundMaxChancePercent. Between light and maximum damage the chance rises linearly.")]
        public float woundMaxDamage = 20f;
        [Tooltip("Percent chance of a wound at woundMaxDamage or more.")]
        public float woundMaxChancePercent = 95f;

        [Tooltip("Relative chance that a wound is a cut (bleeds until bandaged).")]
        public float cutWeight = 50f;

        [Tooltip("Relative chance that a wound is a bruise (slightly slower, heals on its own).")]
        public float bruiseWeight = 35f;

        [Tooltip("Relative chance that a wound is a fracture (much slower and cannot run until splinted).")]
        public float fractureWeight = 15f;

        [Tooltip("Minimum hit damage required for a wound to roll a fracture.")]
        public float fractureMinDamage = 15f;

        [Tooltip("Percent slower stamina regen from a head cut, bruise or splinted fracture.")]
        public float headStaminaRegenPenaltyPercent = 20f;
        [Tooltip("Percent slower stamina regen from an unsplinted head fracture.")]
        public float headFractureStaminaRegenPenaltyPercent = 35f;
        [Tooltip("Percent lower max stamina from a torso injury.")]
        public float torsoMaxStaminaPenaltyPercent = 15f;
        [Tooltip("Percent lower max stamina from an unsplinted torso fracture.")]
        public float torsoFractureMaxStaminaPenaltyPercent = 25f;
        [Tooltip("Percent lower carry limit from an unsplinted torso fracture.")]
        public float torsoFractureCarryLimitPenaltyPercent = 20f;
        [Tooltip("Extra percent slower stamina regen when overloaded with an unsplinted torso fracture.")]
        public float torsoFractureOverloadRegenPenaltyPercent = 15f;

        [Tooltip("Percent slower swing speed from a right arm injury.")]
        public float rightArmSwingSlowPercent = 15f;
        [Tooltip("Percent slower swing speed from an unsplinted right arm fracture.")]
        public float rightArmFractureSwingSlowPercent = 30f;
        [Tooltip("Percent lower melee damage from a right arm injury.")]
        public float rightArmDamagePenaltyPercent = 15f;
        [Tooltip("Percent lower melee damage from an unsplinted right arm fracture.")]
        public float rightArmFractureDamagePenaltyPercent = 30f;

        [Tooltip("Percent extra block stamina cost from a left arm injury.")]
        public float leftArmBlockCostIncreasePercent = 25f;
        [Tooltip("Percent extra block stamina cost from an unsplinted left arm fracture.")]
        public float leftArmFractureBlockCostIncreasePercent = 50f;
        [Tooltip("Percent weaker block damage reduction from a left arm injury.")]
        public float leftArmBlockReductionPenaltyPercent = 20f;
        [Tooltip("Percent weaker block damage reduction from an unsplinted left arm fracture.")]
        public float leftArmFractureBlockReductionPenaltyPercent = 40f;

        [Tooltip("Health lost to bleeding from a cut, each bleed tick.")]
        public float bleedDamage = 1f;

        [Tooltip("Game minutes between bleed ticks while a cut is untreated.")]
        public float bleedEveryMinutes = 5f;

        [Tooltip("Percent slower the player moves with a bruise.")]
        public float bruiseSlowPercent = 10f;

        [Tooltip("Game hours until a bruise heals on its own.")]
        public float bruiseHealHours = 6f;

        [Tooltip("Percent slower the player moves with an unsplinted fracture.")]
        public float fractureSlowPercent = 30f;

        [Tooltip("Game hours after a splint is applied until the fracture finishes healing.")]
        public float splintedFractureHealHours = 24f;

        [Tooltip("Lowest movement speed, as a percent of normal, when wound slowdowns combine.")]
        public float minSpeedPercent = 50f;

        [Tooltip("Thatch needed to craft a bandage.")]
        public int bandageThatch = 2;

        [Tooltip("Twigs needed to craft a splint.")]
        public int splintTwigs = 2;

        [Tooltip("Thatch needed to craft a splint.")]
        public int splintThatch = 1;

        [Tooltip("TESTING ONLY. Spawns one skeleton when the yard starts so you can get hit. Leave off for normal play. Normal skeleton spawning stays disabled.")]
        public bool debugSpawnTestSkeleton = false;

        [Tooltip("TESTING ONLY. 0 = normal random wounds. 1 = every heavy hit causes a cut, 2 = a bruise, 3 = a fracture.")]
        public int debugForceWound = 0;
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
    public class HuntingGroup
    {
        [Tooltip("Game days until a killed animal returns at full health to its starting spot. 0 or less means killed animals never return.")]
        public float respawnGameDays = 1.0f;

        [Tooltip("Rabbit health.")]
        public int rabbitHealth = 20;

        [Tooltip("Deer health.")]
        public int deerHealth = 40;

        [Tooltip("Speed while wandering, in tiles per real second.")]
        public float wanderSpeed = 0.4f;

        [Tooltip("Distance from the player, in tiles, at which rabbits start to flee.")]
        public float rabbitFleeDistance = 2.5f;

        [Tooltip("Distance from the player, in tiles, at which deer start to flee.")]
        public float deerFleeDistance = 3.5f;

        [Tooltip("Distance from the player, in tiles, at which fleeing animals calm down.")]
        public float calmDistance = 7.0f;

        [Tooltip("Rabbit fleeing speed, in tiles per real second. The player walks at 1.6 and runs at 2.88 by default.")]
        public float rabbitFleeSpeed = 1.9f;

        [Tooltip("Deer fleeing speed, in tiles per real second.")]
        public float deerFleeSpeed = 1.85f;

        [Tooltip("Deer fleeing speed multiplier after the deer has been hurt.")]
        public float hurtDeerSpeedMultiplier = 1.35f;

        [Tooltip("Raw meat dropped by a rabbit.")]
        public int rabbitMeat = 1;

        [Tooltip("Raw meat dropped by a deer.")]
        public int deerMeat = 2;

        [Tooltip("Hides dropped by a rabbit.")]
        public int rabbitHides = 1;

        [Tooltip("Hides dropped by a deer.")]
        public int deerHides = 2;

        [Tooltip("XP for killing a rabbit, in addition to XP for landing hits.")]
        public int rabbitKillXp = 20;

        [Tooltip("XP for killing a deer, in addition to XP for landing hits.")]
        public int deerKillXp = 40;
    }



    [System.Serializable]
    public class DropItemsGroup
    {
        [Tooltip("Distance from the player's feet to a dropped item, in tiles.")]
        public float distanceTiles = 0.9f;
        [Tooltip("Preferred spacing between dropped items, in tiles.")]
        public float separationTiles = 0.4f;
        [Tooltip("Size of a dropped item's icon on the ground, in tiles.")]
        public float iconLengthTiles = 0.5f;
        [Tooltip("Pickup distance in tiles. Matches the existing pickup flow.")]
        public float pickupRadiusTiles = 1.5f;
        [Tooltip("Mouse movement in pixels needed for a press-and-release drag.")]
        public float dragThresholdPixels = 8f;

        public int canvasOrder = 240;
        public float uiScale = 1f;
        public float panelWidth = 360f;
        public float panelHeight = 190f;
        public float titleY = 60f;
        public float amountY = 10f;
        public float errorY = -75f;
        public float actionY = -43f;
        public float minusX = -110f;
        public float plusX = 110f;
        public float leftActionX = -112f;
        public float rightActionX = 112f;
        public float smallButtonWidth = 44f;
        public float actionWidth = 100f;
        public float buttonHeight = 36f;
        public int fontSize = 18;
        public int placeholderPixels = 16;
        public float placeholderPixelsPerUnit = 16f;
        public Color shadeColor = new Color(0f, 0f, 0f, 0.35f);
        public Color panelColor = new Color(0.10f, 0.11f, 0.09f, 0.98f);
        public Color buttonColor = new Color(0.28f, 0.29f, 0.24f, 1f);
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
        public int packCols = 6;

        [Tooltip("Rows in the player's pack grid.")]
        public int packRows = 6;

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

        public int EffectiveCellSize
        {
            get { return YardCozyArt.UiEnabled ? YardInventoryArt.EffectiveCozyCellSize() : Mathf.Max(8, cellSize); }
        }

        public int EffectiveHotbarSlotSize
        {
            get { return YardCozyArt.UiEnabled ? (EffectiveCellSize >= 60 ? 66 : 44) : Mathf.Max(24, hotbarSlotSize); }
        }

        public int EffectiveIconSize
        {
            get { return YardCozyArt.UiEnabled ? (EffectiveCellSize >= 60 ? 48 : 32) : Mathf.Max(16, cellSize - 8); }
        }

        public int CellPitch
        {
            get
            {
                // HD slate cells are the full 32 px tile and sit edge to edge.
                if (YardInventoryArt.HdUi) return EffectiveCellSize;
                return EffectiveCellSize + Mathf.Max(0, cellBorder) * 2 + Mathf.Max(0, cellGutter);
            }
        }

        public int ItemPixelWidth(int w)
        {
            int p = CellPitch;
            int c = EffectiveCellSize;
            return Mathf.Max(c, p * Mathf.Max(1, w) - (p - c));
        }

        public int ItemPixelHeight(int h)
        {
            int p = CellPitch;
            int c = EffectiveCellSize;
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
    public PickingGroup picking = new PickingGroup();
    public BerriesGroup berries = new BerriesGroup();
    public CookingGroup cooking = new CookingGroup();
    public DurabilityGroup durability = new DurabilityGroup();
    public WeaponsGroup weapons = new WeaponsGroup();
    public SkillBooksGroup skillBooks = new SkillBooksGroup();
    // Proposed values for later cards. Nothing reads this group yet.
    public FutureGroup future = new FutureGroup();
    public WoundsGroup wounds = new WoundsGroup();

    public StaminaGroup stamina = new StaminaGroup();

    [System.Serializable]
    public class FarmingGroup
    {
        public float tillRangeTiles = 1.8f;
        public float plantRangeTiles = 1.8f;
        public float waterRangeTiles = 1.8f;
        public float harvestRangeTiles = 1.8f;
        public int plotsPerWaterDrink = 3;
        public float wateringDurationDays = 1f;
        public float turnipGrowDays = 3f;
        public float wheatGrowDays = 4f;
        public int harvestMinCrops = 2;
        public int harvestMaxCrops = 3;
        public int harvestSeedBonus = 1;
        public float wildSeedDropChance = 0.20f;
        public int turnipHunger = 20;
        public int wheatPerBread = 2;
        public float wheatCookMinutes = 15f;
        public int hoeTwigCost = 3;
        public int hoeStoneCost = 2;
        public int hoeThatchCost = 1;
        public float labelCharacterSize = 0.06f;
        public float waterTileThreshold = 0.35f;
        public float wheatSeedShare = 0.5f;
        public float seedDropLengthTiles = 0.35f;
        public float sproutStageEnd = 0.33f;
        public float shootStageEnd = 0.66f;
    }

    public DefenseGroup defense = new DefenseGroup();
    public FarmingGroup farming = new FarmingGroup();

    public class CharacterCreationGroup
    {
        public int baseSkillPoints = 6;
        public int maxPointsPerSkill = 3;
        public int wildernessBonusPoints = 4;
        public int strongBackCost = 2;
        public float strongBackExtraKg = 15f;
        public int fastLearnerCost = 2;
        public float fastLearnerXpMultiplier = 1.25f;
        public int weakStomachBonus = 2;
        public float weakStomachHungerMultiplier = 1.30f;
        public int lightSleeperBonus = 2;
        public float lightSleeperSleepRestoreMultiplier = 0.70f;
        public int spawnSearchRadiusTiles = 10;
        public float spawnClearanceTiles = 1.25f;
        public float spawnMaxWater = 0.05f;
    }

    public CharacterCreationGroup charCreation = new CharacterCreationGroup();

    public SeedMenuGroup seedMenu = new SeedMenuGroup();

    public MapGroup map = new MapGroup();

    public HuntingGroup hunting = new HuntingGroup();

    public DropItemsGroup dropItems = new DropItemsGroup();

    public GridInventoryGroup gridInventory = new GridInventoryGroup();

    public class CampBuildGroup
    {
        public float placementRangeTiles = 2.2f;
        public float interactRangeTiles = 1.6f;
        public int maxShelterTiles = 64;
        public int wallLogs = 1;
        public int wallThatch = 1;
        public int doorLogs = 2;
        public int doorThatch = 2;
        public int bedLogs = 2;
        public int bedThatch = 6;
        public int chestLogs = 8;
        public int workbenchLogs = 10;
        public float labelCharacterSize = 0.06f;
    }

    public CampBuildGroup campBuild = new CampBuildGroup();

    public class RoutineGroup
    {
        public float wakeHour = 6f;
        public float workStartHour = 8f;
        public float lunchStartHour = 12f;
        public float lunchEndHour = 13f;
        public float workEndHour = 18f;
        public float supperEndHour = 19.5f;
        public float sleepHour = 20f;
        public float maxStaggerMinutes = 15f;
        public float walkTilesPerSecond = 1.3f;
        public float wanderRadiusTiles = 2.0f;
        public float timeSkipSnapMinutes = 20f;
        public Vector2 townOriginOffsetTiles = new Vector2(10f, 0f);
        public float wanderMinSeconds = 2.5f;
        public float wanderMaxSeconds = 5.5f;
        public float plazaRouteDistanceTiles = 4.5f;
        public float plazaWaypointRadiusTiles = 1.2f;
        public float arrivalRadiusTiles = 0.25f;
        public float pathRetrySeconds = 1f;
        public float maxTownWater = 0.05f;
        public int townSearchRadiusTiles = 40;
        public float townSearchStepTiles = 4f;
        public float townMinDistanceTiles = 8f;
        public float pathGridTiles = 0.5f;
        public float pathExtentTiles = 10f;
        public float pathSampleTiles = 0.15f;
        public int pathSmoothingSteps = 12;
        public float npcFootOffsetTiles = 0.4f;
        public float treeClearanceTiles = 0.85f;
        public float boulderClearanceTiles = 0.55f;
        public float bushClearanceTiles = 0.45f;
        public float destinationSeparationTiles = 1.2f;
        public float labelCharacterSize = 0.055f;
    }

    public RoutineGroup routines = new RoutineGroup();

    public class WeatherGroup
    {
        [Tooltip("Game hours between deterministic weather rolls.")]
        public float rollIntervalHours = 3.0f;

        [Tooltip("Relative weight for Clear weather (default 50%).")]
        public int clearChancePercent = 50;

        [Tooltip("Relative weight for Rain weather (default 25%).")]
        public int rainChancePercent = 25;

        [Tooltip("Relative weight for Fog weather (default 15%).")]
        public int fogChancePercent = 15;

        [Tooltip("Relative weight for Storm weather (default 10%).")]
        public int stormChancePercent = 10;

        [Tooltip("Game minutes of rain or storm exposure before an unsheltered lit campfire goes out.")]
        public float rainExtinguishMinutes = 10.0f;

        [Tooltip("Sight range multiplier during fog (0.5 = 50% of normal).")]
        public float fogSightMultiplier = 0.5f;

        [Tooltip("Placeholder rain streak count during normal rain.")]
        public int rainDrops = 48;

        [Tooltip("Placeholder rain streak count during a storm.")]
        public int stormRainDrops = 90;

        [Tooltip("Overlay tint alpha during rain (0 to 1, no lighting change).")]
        public float rainTintAlpha = 0.10f;

        [Tooltip("Overlay tint alpha during a storm (0 to 1, no lighting change).")]
        public float stormTintAlpha = 0.18f;

        [Tooltip("Overlay tint alpha during fog (0 to 1, no lighting change).")]
        public float fogTintAlpha = 0.24f;
    }

    [System.Serializable]
    public class WarmthGroup
    {
        [Tooltip("Maximum warmth value.")]
        public float maxWarmth = 100f;

        [Tooltip("Warmth value at the start of a new game.")]
        public float startWarmth = 100f;

        [Tooltip("Game hour when cold night hours begin (24h clock).")]
        public int coldStartHour = 20;

        [Tooltip("Game hour when cold night hours end (24h clock).")]
        public int coldEndHour = 5;

        [Tooltip("Warmth lost per game hour during cold night hours.")]
        public float nightDrainPerHour = 10f;

        [Tooltip("Extra warmth lost per game hour during rain.")]
        public float rainDrainPerHour = 5f;

        [Tooltip("Extra warmth lost per game hour during a storm.")]
        public float stormDrainPerHour = 10f;

        [Tooltip("Distance in tiles within which a lit campfire warms the player.")]
        public float campfireRangeTiles = 3f;

        [Tooltip("Warmth recovered per game hour near a lit campfire.")]
        public float campfireRecoverPerHour = 30f;

        [Tooltip("Warmth recovered per game hour during mild, clear daytime.")]
        public float mildDayRecoverPerHour = 5f;

        [Tooltip("Warmth drain multiplier while wearing a hide cloak (0.5 = 50% less drain).")]
        public float cloakDrainMultiplier = 0.5f;

        [Tooltip("Warmth threshold at or below which the Cold warning appears.")]
        public float coldWarningThreshold = 25f;

        [Tooltip("Warmth at or below this percentage of maximum is freezing and drains health.")]
        public float freezingThresholdPercent = 10f;

        [Tooltip("Health lost per game hour while freezing.")]
        public float freezingHealthDrainPerHour = 2f;

        [Tooltip("Hides needed to craft a hide cloak.")]
        public int hideCloakHides = 2;

        [Tooltip("Thatch needed to craft a hide cloak.")]
        public int hideCloakThatch = 1;
    }

    public WeatherGroup weather = new WeatherGroup();
    public WarmthGroup warmth = new WarmthGroup();

    public class CleanlinessGroup
    {
        [Tooltip("Maximum cleanliness value (100 = clean).")]
        public float maxCleanliness = 100f;

        [Tooltip("Cleanliness at the start of a new game.")]
        public float startCleanliness = 100f;

        [Tooltip("Show the cleanliness indicator on the HUD when cleanliness is below this value.")]
        public float indicatorThreshold = 50f;

        [Tooltip("At or below this value, the player is considered dirty.")]
        public float dirtyThreshold = 40f;

        [Tooltip("Cleanliness lost per axe hit on a tree.")]
        public float dirtPerTreeHit = 0.5f;

        [Tooltip("Cleanliness lost per pickaxe hit on a boulder.")]
        public float dirtPerBoulderHit = 0.5f;

        [Tooltip("Cleanliness lost per combat hit landed or received.")]
        public float dirtPerCombatHit = 2.0f;

        [Tooltip("Cleanliness lost for sleeping rough (hook for future rough sleep).")]
        public float dirtPerRoughSleep = 20.0f;

        [Tooltip("Merchant price penalty fraction when dirty (0.15 = 15% worse buy/sell prices).")]
        public float dirtyPricePenalty = 0.15f;

        [Tooltip("Daily illness roll chance (%) when clean.")]
        public float cleanDailyIllnessChancePercent = 3.0f;

        [Tooltip("Daily illness roll chance (%) when dirty.")]
        public float dirtyDailyIllnessChancePercent = 12.0f;

        [Tooltip("Base illness chance (%) when eating raw meat.")]
        public float rawMeatIllnessChancePercent = 15.0f;

        [Tooltip("Extra illness chance (percentage points) when eating raw meat while dirty.")]
        public float dirtyRawMeatExtraChancePercent = 10.0f;

        [Tooltip("How many game hours a basic illness lasts.")]
        public float illnessDurationHours = 12.0f;

        [Tooltip("Maximum stamina reduction fraction while ill (0.15 = 15% lower max stamina).")]
        public float illnessStaminaPenalty = 0.15f;
    }

    public CleanlinessGroup cleanliness = new CleanlinessGroup();

    public class MentalStateGroup
    {
        [Tooltip("Maximum mental state value.")]
        public float maxMentalState = 100f;

        [Tooltip("Mental state at the start of a new game.")]
        public float startMentalState = 100f;

        [Tooltip("Below this value (down to lowThreshold), HUD shows Uneasy.")]
        public float uneasyThreshold = 60f;

        [Tooltip("Below this value, HUD shows Shaken, aim deviates, and stamina drains faster.")]
        public float lowThreshold = 30f;

        [Tooltip("Game hour when night starts for mental state (24h clock, no lighting change).")]
        public int nightStartHour = 20;

        [Tooltip("Game hour when night ends for mental state (24h clock, no lighting change).")]
        public int nightEndHour = 5;

        [Tooltip("Hunger at or below which mental state drains.")]
        public int starvingThreshold = 10;

        [Tooltip("Mental state lost per game hour while starving.")]
        public float starvingDrainPerHour = 2f;

        [Tooltip("Health at or below which mental state drains.")]
        public int hurtThreshold = 40;

        [Tooltip("Mental state lost per game hour while hurt.")]
        public float hurtDrainPerHour = 2f;

        [Tooltip("Mental state lost per game hour while alone at night outside campfire range.")]
        public float nightAloneDrainPerHour = 2f;

        [Tooltip("Mental state lost when killing an animal.")]
        public float animalKillDrop = 1f;

        [Tooltip("Mental state lost when killing a skeleton.")]
        public float skeletonKillDrop = 2f;

        [Tooltip("Mental state lost when killing a person.")]
        public float personKillDrop = 8f;

        [Tooltip("Distance in tiles within which a lit campfire calms the player.")]
        public float campfireRangeTiles = 3f;

        [Tooltip("Mental state recovered per game hour near a lit campfire.")]
        public float campfireRecoverPerHour = 3f;

        [Tooltip("Mental state recovered per eaten portion of cooked food.")]
        public float cookedFoodRecover = 5f;

        [Tooltip("Mental state recovered after sleeping until morning.")]
        public float sleepRecover = 20f;

        [Tooltip("Maximum random aim deviation in degrees (left or right) when Shaken.")]
        public float maxAimDeviationDegrees = 20f;

        [Tooltip("Stamina drain multiplier when Shaken (1.25 = 25% faster drain).")]
        public float lowStaminaDrainMultiplier = 1.25f;
    }

    public MentalStateGroup mentalState = new MentalStateGroup();

    public BowGroup bow = new BowGroup();

    [System.Serializable]
    public class BowGroup
    {
        // Bow and arrows (card/bow-arrows).
        [Tooltip("Damage of one arrow before the Bow skill bonus.")]
        public int bowDamage = 16;

        [Tooltip("Real seconds one bow shot takes, from click to being able to shoot again.")]
        public float bowShotSeconds = 0.7f;

        [Tooltip("Real seconds after the click before the arrow is released.")]
        public float bowReleaseSeconds = 0.3f;

        [Tooltip("Arrow flight speed, in tiles per second.")]
        public float arrowSpeedTilesPerSecond = 9f;

        [Tooltip("How far an arrow flies before it falls, in tiles.")]
        public float arrowRangeTiles = 8f;

        [Tooltip("Hit radius of a flying arrow, in tiles.")]
        public float arrowHitRadiusTiles = 0.3f;

        [Tooltip("Chance, in percent, that a shot arrow can be picked up again where it stops. Otherwise it is lost.")]
        public float arrowRecoverChancePercent = 60f;

        [Tooltip("Length of a flying arrow, in tiles.")]
        public float arrowLengthTiles = 0.6f;

        [Tooltip("Length of an arrow lying on the ground, in tiles.")]
        public float arrowGroundLengthTiles = 0.6f;

        [Tooltip("Sticks needed to craft arrows.")]
        public int arrowRecipeSticks = 1;

        [Tooltip("Flint needed to craft arrows.")]
        public int arrowRecipeFlint = 1;

        [Tooltip("Arrows made by one craft.")]
        public int arrowsPerCraft = 4;

        [Tooltip("Real seconds the No arrows message stays on screen.")]
        public float noArrowsMessageSeconds = 1.5f;

        [Tooltip("TESTING ONLY. Arrows placed in the starting chest so the bow can be tested. Set to 0 for no test arrows.")]
        public int debugTestArrowsInChest = 20;
    }

    public SneakGroup sneak = new SneakGroup();

    [System.Serializable]
    public class SneakGroup
    {
        // Sneaking (card/sneaking).
        [Tooltip("Key that turns sneaking on and off.")]
        public KeyCode sneakKey = KeyCode.C;

        [Tooltip("Walking speed while sneaking, as a fraction of normal walking speed. 0.5 means half speed.")]
        public float sneakMoveFraction = 0.5f;

        [Tooltip("How far enemies and animals notice a sneaking player, as a fraction of their normal detection distance. 0.5 means half as far.")]
        public float sneakDetectionFraction = 0.5f;

        [Tooltip("How far a skeleton notices a sneaking player, in tiles. A player who is not sneaking is noticed from any distance.")]
        public float skeletonDetectionTiles = 6f;

        [Tooltip("A skeleton that noticed a sneaking player gives up when the player gets farther than this, in tiles.")]
        public float skeletonLoseInterestTiles = 9f;
    }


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

    public ArmorGroup armor = new ArmorGroup();

    [System.Serializable]
    public class ArmorGroup
    {
        // Armor (card/armor). Reduction is a percent of the combat damage left after blocking.
        [Tooltip("Mail (chest): percent of combat damage it stops.")]
        public float mailReductionPercent = 25f;

        [Tooltip("Leather armor (chest): percent of combat damage it stops.")]
        public float leatherArmorReductionPercent = 15f;

        [Tooltip("Leather cap (head): percent of combat damage it stops.")]
        public float leatherCapReductionPercent = 6f;

        [Tooltip("Leather gloves (hands): percent of combat damage it stops.")]
        public float leatherGlovesReductionPercent = 4f;

        [Tooltip("Leather pants (legs): percent of combat damage it stops.")]
        public float leatherPantsReductionPercent = 8f;

        [Tooltip("Leather boots (feet): percent of combat damage it stops.")]
        public float leatherBootsReductionPercent = 4f;

        [Tooltip("Most damage, in percent, that all worn armor together can stop.")]
        public float maxTotalReductionPercent = 75f;

        [Tooltip("TESTING ONLY. Puts a leather cap, gloves, pants, boots and leather armor in the starting chest. Turn off before moving to main.")]
        public bool debugTestArmorInChest = true;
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

    [System.Serializable]
    public class StatusPanelGroup
    {
        [Tooltip("Screen anchor: (1, 1) is top-right, (0, 1) is top-left. Use a top anchor.")]
        public Vector2 anchor = new Vector2(1.0f, 1.0f);
        [Tooltip("Offset from the screen anchor in reference-resolution pixels.")]
        public Vector2 position = new Vector2(-24.0f, -24.0f);
        public Vector2 referenceResolution = new Vector2(1920.0f, 1080.0f);
        public float scaleMatch = 0.5f;
        public int sortingOrder = 100;
        [Tooltip("Use 16 px icons instead of 24 px icons.")]
        public bool smallIcons = false;
        [Tooltip("Leave off until Torrence approves the Resources/StatusUI art.")]
        public bool useApprovedStatusArt = false;
        public float width = 230.0f;
        public float rowHeight = 26.0f;
        public float padding = 8.0f;
        public float gap = 7.0f;
        public float barHeight = 6.0f;
        public float valueWidth = 38.0f;
        public int fontSize = 15;
        public int iconFontSize = 19;
        public float borderWidth = 2.0f;
        public float indicatorSpacing = 5.0f;
        public float indicatorTextWidth = 24.0f;
        public float tooltipWidth = 280.0f;
        public float tooltipHeight = 150.0f;
        public int tooltipFontSize = 16;
        [Tooltip("Clock position measured from the top-right corner.")]
        public Vector2 clockPosition = new Vector2(-266.0f, -24.0f);
        [Tooltip("Message position measured from the top-right corner.")]
        public Vector2 messagePosition = new Vector2(-266.0f, -250.0f);
        [Tooltip("At or below this fraction, a stat is low.")]
        public float lowThreshold = 0.30f;
        [Tooltip("At or below this fraction, a stat is critical.")]
        public float criticalThreshold = 0.10f;
        public Color backgroundColor = new Color(0.09f, 0.08f, 0.07f, 0.92f);
        public Color borderColor = new Color(0.43f, 0.35f, 0.24f, 1.0f);
        public Color trackColor = new Color(0.22f, 0.2f, 0.18f, 1.0f);
        public Color textColor = new Color(0.94f, 0.9f, 0.8f, 1.0f);
        public Color iconTextColor = new Color(1.0f, 0.98f, 0.92f, 1.0f);
        public Color iconOutlineColor = new Color(0.05f, 0.04f, 0.03f, 1.0f);
        public Color normalColor = new Color(0.57f, 0.7f, 0.43f, 1.0f);
        public Color lowColor = new Color(0.88f, 0.66f, 0.28f, 1.0f);
        public Color criticalColor = new Color(0.88f, 0.32f, 0.27f, 1.0f);
        public Color artTint = new Color(1.0f, 1.0f, 1.0f, 1.0f);
    }

    public StatusPanelGroup statusPanel = new StatusPanelGroup();

    [System.Serializable]
    public class ManaGroup
    {
        [Tooltip("Maximum mana.")]
        public float maxMana = 100f;
        [Tooltip("Passive mana regenerated per game hour.")]
        public float baseRegenPerHour = 4f;
        [Tooltip("Mana regenerated per game hour while resting near a lit campfire.")]
        public float campfireRegenPerHour = 18f;
        [Tooltip("Distance in tiles from a lit campfire for faster mana regeneration.")]
        public float campfireRangeTiles = 4f;
        [Tooltip("Mana regeneration multiplier when mental state is low.")]
        public float lowMentalMultiplier = 0.5f;
    }

    public ManaGroup mana = new ManaGroup();

    [System.Serializable]
    public class InjuryOverlayGroup
    {
        public float mildIntensity = 1f;
        public float severeIntensity = 1f;
        public float headMildIntensity = 1f;
        public float headSevereIntensity = 1f;
        [Tooltip("Multiplier for the head ghost mask's own alpha.")] public float ghostIntensity = 1f;
        [Tooltip("Daze star height above the drawn character's feet, in units (16 pixels = 1 unit).")]
        public float starsHeight = 1.8125f;
        [Tooltip("Additional height while a helmet is equipped. The default base height clears every frame with or without a helmet.")]
        public float starsHelmetExtraHeight = 0f;
        [Tooltip("Directional adjustment added to the daze star height.")] public float starsSouthOffset = 0f;
        [Tooltip("Directional adjustment added to the daze star height.")] public float starsNorthOffset = 0f;
        [Tooltip("Directional adjustment added to the daze star height.")] public float starsEastOffset = 0f;
        [Tooltip("Directional adjustment added to the daze star height.")] public float starsWestOffset = 0f;
        [Tooltip("Seconds to fade in or out.")] public float fadeSeconds = 0.5f;
    }

    public InjuryOverlayGroup injuryOverlay = new InjuryOverlayGroup();

    [System.Serializable]
    public class QaFixesGroup
    {
        public Vector2 debugBannerPosition = new Vector2(16f, 16f);
        public Vector2 autoplayStatusPosition = new Vector2(310f, 8f);
        public Vector2 autoplayStatusSize = new Vector2(280f, 42f);
        public float windowScreenMargin = 12f;
        public float windowGap = 12f;
        public float windowAboveHeight = 56f;
        public Vector2 startingChestPositionTiles = new Vector2(-2.6f, 0.2f);
        public float startingTreeClearRadiusTiles = 3.5f;
        public float startingTreeFoliageHeightTiles = 6.5f;
        public float startingTreeFoliageHalfWidthTiles = 2f;
        public float npcLabelDistanceTiles = 4f;
        public float npcLabelWidthPerCharacterTiles = 0.16f;
        public float npcLabelLineHeightTiles = 0.38f;
        public float npcLabelGapTiles = 0.1f;
        public int npcLabelOffsetAttempts = 4;
        public int startingSwordHotbarSlot = 0;
        public int startingWaterHotbarSlot = 1;
    }

    public QaFixesGroup qaFixes = new QaFixesGroup();

    public enum WorldSizeChoice
    {
        Chunks32x32 = 32,
        Chunks64x64 = 64
    }

    [System.Serializable]
    public class PlacementGroup
    {
        [Tooltip("Counts below are for this world size and increase proportionally for larger worlds.")]
        public int referenceWorldSizeChunks = 32;
        public int minTowns = 2;
        public int maxTowns = 4;
        public float minTownSpacingChunks = 3.5f;
        public float minTownFromStartChunks = 1.5f;
        public float firstTownMaxDistanceChunks = 3.6f;
        public float townRadiusTiles = 10f;
        public float maxCastleFromTownChunks = 2f;
        public float castleRadiusTiles = 9f;
        public int banditGroundCount = 2;
        public float minBanditFromTownChunks = 3f;
        public float banditRadiusTiles = 9f;
        public int wildAreaCount = 4;
        public float wildOuterFraction = 0.25f;
        public float wildRadiusTiles = 10f;
        public float roadWidthTiles = 2.6f;
        public float roadGridStepTiles = 8f;
        public int maxRoadSearchSteps = 16000;
        public float startRoadOffsetTiles = 5.5f;
        public float scatterClearanceTiles = 0.5f;
        public int maxLayoutAttempts = 4;
        [Tooltip("Extra distance between placed areas and the coastline, which is inside the ocean border.")]
        public float edgeClearanceTiles = 2f;
        [Tooltip("Off: locations appear on the map when their area is explored. On: all locations show from the start.")]
        public bool showAllLocationsOnMap = false;
        public int overlayPixelsPerTile = 2;
        public int overlaySortingOrder = -15;
        public float signCharacterSize = 0.055f;
        public Color roadColor = new Color(0.60f, 0.49f, 0.33f, 0.88f);
        public Color bridgeColor = new Color(0.55f, 0.37f, 0.20f, 1f);
        public Color bridgeRailColor = new Color(0.32f, 0.20f, 0.10f, 1f);
        public Color townGroundColor = new Color(0.68f, 0.63f, 0.52f, 0.82f);
        public Color castleGroundColor = new Color(0.52f, 0.53f, 0.56f, 0.88f);
        public Color campGroundColor = new Color(0.34f, 0.27f, 0.21f, 0.78f);
    }

    public PlacementGroup placement = new PlacementGroup();

    [System.Serializable]
    public class AreaSpawnEntry
    {
        public YardSpawnCreature creature;
        [Tooltip("Relative chance of choosing this creature from the area's table. 0 disables it.")]
        public float weight = 1f;
        public AreaSpawnEntry() {}
        public AreaSpawnEntry(YardSpawnCreature creature, float weight) { this.creature = creature; this.weight = weight; }
    }

    [System.Serializable]
    public class AreaSpawnTable
    {
        public YardSpawnArea area;
        [Tooltip("Spawn rolls per full chunk. Biomes and terrain scale this by how much of the chunk they cover. Castle, Bandit Ground and Wild Area use this many rolls per placed region.")]
        public int spawnRolls;
        [Tooltip("Chance that each roll produces a creature.")]
        public float spawnChance;
        public System.Collections.Generic.List<AreaSpawnEntry> entries = new System.Collections.Generic.List<AreaSpawnEntry>();

        public AreaSpawnTable() {}
        public AreaSpawnTable(YardSpawnArea area, int rolls, float chance, params AreaSpawnEntry[] items)
        {
            this.area = area; spawnRolls = rolls; spawnChance = chance;
            entries.AddRange(items);
        }
    }

    [System.Serializable]
    public class AreaSpawnsGroup
    {
        [Tooltip("Maximum rabbits and deer per loaded chunk, including killed animals waiting to respawn.")]
        public int maxAnimalsPerChunk = 5;
        [Tooltip("Maximum natural test enemies per loaded chunk. Manual F8 enemies are separate.")]
        public int maxEnemiesPerChunk = 3;
        [Tooltip("No animals or natural test enemies spawn within this distance of the world start or the character's starting point.")]
        public float startClearanceTiles = 12.0f;
        [Tooltip("Natural test enemies keep at least this distance from the world start and the character's starting point.")]
        public float enemyStartClearanceTiles = 20.0f;
        [Tooltip("Extra distance around towns where animals and natural test enemies do not spawn.")]
        public float townClearanceTiles = 3.0f;
        [Tooltip("Radius of the existing NPC settlement, which is kept clear like other towns.")]
        public float npcTownRadiusTiles = 8.0f;
        [Tooltip("Natural test enemies appear only when the player is at least this far away.")]
        public float enemyPlayerDistanceTiles = 8.0f;
        [Tooltip("Game days until a killed natural test enemy returns. 0 or less means never.")]
        public float enemyRespawnGameDays = 1.0f;
        [Tooltip("Real seconds between checks for enemy spawns and respawns.")]
        public float checkSeconds = 1.0f;
        [Tooltip("Shore value at or above which dry ground uses the Shore table.")]
        public float shoreThreshold = 0.15f;
        [Tooltip("Highest water value on which creatures can spawn.")]
        public float maxWater = 0.05f;
        [Tooltip("Highest shore value on which creatures can spawn.")]
        public float maxShore = 0.55f;
        [Tooltip("Distance kept between spawns and the coastline inside the ocean border.")]
        public float edgeClearanceTiles = 2.0f;
        [Tooltip("Distance kept between spawns and the edge of their chunk.")]
        public float chunkInsetTiles = 1.0f;
        [Tooltip("Minimum distance between newly planned creatures.")]
        public float separationTiles = 1.5f;
        [Tooltip("Number of samples along each side of a chunk used to measure its mix of terrain.")]
        public int terrainSamplesPerSide = 6;
        [Tooltip("Attempts to find a valid position for each creature.")]
        public int placementAttempts = 40;
        [Tooltip("Spawn tables. Towns never spawn animals or enemies. Applies to newly generated chunks; start a new game to see changes everywhere.")]
        public System.Collections.Generic.List<AreaSpawnTable> tables = new System.Collections.Generic.List<AreaSpawnTable>
        {
            Table(YardSpawnArea.Forest, 6, 0.8f, new AreaSpawnEntry(YardSpawnCreature.Rabbit, 5f), new AreaSpawnEntry(YardSpawnCreature.Deer, 3f), new AreaSpawnEntry(YardSpawnCreature.Fleer, 1f)),
            Table(YardSpawnArea.DeepWoods, 6, 0.8f, new AreaSpawnEntry(YardSpawnCreature.Rabbit, 2f), new AreaSpawnEntry(YardSpawnCreature.Deer, 3f), new AreaSpawnEntry(YardSpawnCreature.Chaser, 1.5f), new AreaSpawnEntry(YardSpawnCreature.Fleer, 0.5f)),
            Table(YardSpawnArea.Plains, 6, 0.85f, new AreaSpawnEntry(YardSpawnCreature.Rabbit, 4f), new AreaSpawnEntry(YardSpawnCreature.Deer, 1f)),
            Table(YardSpawnArea.Hills, 4, 0.8f, new AreaSpawnEntry(YardSpawnCreature.Rabbit, 1f), new AreaSpawnEntry(YardSpawnCreature.Deer, 1f), new AreaSpawnEntry(YardSpawnCreature.Guard, 1.5f)),
            Table(YardSpawnArea.Shore, 4, 0.7f, new AreaSpawnEntry(YardSpawnCreature.Rabbit, 2f), new AreaSpawnEntry(YardSpawnCreature.Fleer, 1f)),
            Table(YardSpawnArea.Road, 3, 0.6f, new AreaSpawnEntry(YardSpawnCreature.Fleer, 1f), new AreaSpawnEntry(YardSpawnCreature.Chaser, 1f)),
            Table(YardSpawnArea.Castle, 2, 1f, new AreaSpawnEntry(YardSpawnCreature.Guard, 1f)),
            Table(YardSpawnArea.BanditGround, 3, 1f, new AreaSpawnEntry(YardSpawnCreature.Chaser, 2f), new AreaSpawnEntry(YardSpawnCreature.Guard, 2f), new AreaSpawnEntry(YardSpawnCreature.Fleer, 1f)),
            Table(YardSpawnArea.WildArea, 4, 1f, new AreaSpawnEntry(YardSpawnCreature.Deer, 2f), new AreaSpawnEntry(YardSpawnCreature.Rabbit, 1f), new AreaSpawnEntry(YardSpawnCreature.Chaser, 1f), new AreaSpawnEntry(YardSpawnCreature.Guard, 1f))
        };

        static AreaSpawnTable Table(YardSpawnArea area, int rolls, float chance, params AreaSpawnEntry[] items)
        {
            return new AreaSpawnTable(area, rolls, chance, items);
        }
    }

    public AreaSpawnsGroup areaSpawns = new AreaSpawnsGroup();

    [System.Serializable]
    public class GeneratedTownsGroup
    {
        [Tooltip("Build generated towns at the town spots chosen by world placement.")]
        public bool enabled = true;
        [Tooltip("Hide the earlier placeholder town houses so the generated town is shown instead.")]
        public bool replaceTownPlaceholders = true;
        [Tooltip("Real seconds between checks for towns whose chunks loaded or unloaded.")]
        public float checkSeconds = 0.5f;
        public int minExtraHouses = 1;
        public int maxExtraHouses = 3;
        public float buildingRingTiles = 6.2f;
        public float buildingWidthTiles = 2.8f;
        public float buildingDepthTiles = 2.2f;
        public float wellSizeTiles = 1.1f;
        public float noticeBoardWidthTiles = 1.2f;
        public float noticeBoardHeightTiles = 0.8f;
        public float pathWidthTiles = 0.9f;
        public float fenceSpacingTiles = 1.1f;
        [Tooltip("Fence gaps are left where a road passes within this distance, in tiles.")]
        public float roadGapTiles = 1.6f;
        public float maxStaggerMinutes = 15f;
        public Color houseColor = new Color(0.70f, 0.54f, 0.36f, 1f);
        public Color innColor = new Color(0.62f, 0.42f, 0.30f, 1f);
        public Color blacksmithBuildingColor = new Color(0.42f, 0.40f, 0.40f, 1f);
        public Color farmColor = new Color(0.66f, 0.58f, 0.32f, 1f);
        public Color wellColor = new Color(0.45f, 0.50f, 0.58f, 1f);
        public Color noticeBoardColor = new Color(0.50f, 0.34f, 0.18f, 1f);
        public Color pathColor = new Color(0.62f, 0.52f, 0.36f, 0.9f);
        public Color fenceColor = new Color(0.40f, 0.27f, 0.15f, 1f);
        public Color blacksmithColor = new Color(0.68f, 0.32f, 0.24f, 1f);
        public Color innkeeperColor = new Color(0.55f, 0.36f, 0.66f, 1f);
        public Color farmerColor = new Color(0.36f, 0.60f, 0.30f, 1f);
        public Color villagerColor = new Color(0.40f, 0.50f, 0.70f, 1f);
    }

    public GeneratedTownsGroup generatedTowns = new GeneratedTownsGroup();

    [System.Serializable]
    public class ContractsGroup
    {
        [Tooltip("How close the player must stand to a notice board to read it, in tiles.")]
        public float interactRangeTiles = 1.8f;
        [Tooltip("How far around a town the board looks for nearby areas, in chunks.")]
        public float nearbyRadiusChunks = 6f;
        public int maxActiveContracts = 3;
        public int gatherCount = 4;
        public int fetchCount = 2;
        public int killAnimalCount = 2;
        public int killEnemyCount = 2;
        public int gatherRewardLogs = 2;
        public int fetchRewardMeat = 2;
        public int killRewardHides = 2;
    }

    public ContractsGroup contracts = new ContractsGroup();

    [System.Serializable]
    public class TownServicesGroup
    {
        public bool enabled = true;
        [Tooltip("How close the player must stand to a trainer or the innkeeper, in tiles.")]
        public float interactRangeTiles = 1.8f;
        public string blacksmithArmorCostId = "hide";
        public int blacksmithArmorCost = 3;
        public string blacksmithBowCostId = "log";
        public int blacksmithBowCost = 3;
        public string farmerMealCostId = "berries";
        public int farmerMealCost = 4;
        public string bedCostId = "hide";
        public int bedCost = 1;
        public string breadCostId = "twig";
        public int breadCost = 3;
        public string cookedMeatCostId = "hide";
        public int cookedMeatCost = 1;
    }

    public TownServicesGroup townServices = new TownServicesGroup();

    [System.Serializable]
    public class NotorietyGroup
    {
        public bool enabled = true;
        [Tooltip("Notoriety added for taking from a town-owned container without being seen.")]
        public float theftNotoriety = 10f;
        [Tooltip("Notoriety added instead when a townsfolk sees the theft.")]
        public float witnessedTheftNotoriety = 25f;
        [Tooltip("Normal distance, in tiles, at which townsfolk can see a theft. Sneaking shortens it.")]
        public float witnessRangeTiles = 8f;
        [Tooltip("Notoriety lost per game day.")]
        public float decayPerGameDay = 5f;
        [Tooltip("At or above this notoriety, nearby townsfolk warn the player.")]
        public float warnThreshold = 10f;
        [Tooltip("At or above this notoriety, the player is a known criminal and pays higher item prices.")]
        public float criminalThreshold = 25f;
        [Tooltip("At or above this notoriety, trainers, the tavern and notice boards refuse service.")]
        public float refuseServiceThreshold = 50f;
        [Tooltip("Price multiplier for known criminals.")]
        public float criminalPriceMultiplier = 1.5f;
        [Tooltip("How close the player must be to a town-owned container to take from it, in tiles.")]
        public float containerRangeTiles = 1.6f;
        [Tooltip("Distance from a town, in tiles, within which townsfolk warnings apply.")]
        public float townWarningRangeTiles = 14f;
        public float warningCooldownSeconds = 20f;
    }

    public NotorietyGroup notoriety = new NotorietyGroup();

    [System.Serializable]
    public class HitFeedbackGroup
    {
        public bool enabled = true;
        [Tooltip("Real seconds the game briefly freezes after a hit.")]
        public float pauseSeconds = 0.06f;
        [Tooltip("Time scale during the brief freeze. 0 stops time completely.")]
        public float pauseTimeScale = 0f;
        public int particleCount = 6;
        public float particleSizeTiles = 0.12f;
        public float particleSpeedTiles = 2.2f;
        public float particleSeconds = 0.28f;
        public Color enemyColor = new Color(0.85f, 0.18f, 0.16f, 1f);
        public Color treeColor = new Color(0.62f, 0.42f, 0.22f, 1f);
        public Color rockColor = new Color(0.62f, 0.62f, 0.64f, 1f);
    }

    public HitFeedbackGroup hitFeedback = new HitFeedbackGroup();

    [System.Serializable]
    public class PinnedRecipeGroup
    {
        public bool enabled = true;
        [Tooltip("Position of the pinned recipe box from the top-left corner, in reference pixels.")]
        public Vector2 hudPosition = new Vector2(20f, -230f);
        public Vector2 hudSize = new Vector2(300f, 150f);
    }

    public PinnedRecipeGroup pinnedRecipe = new PinnedRecipeGroup();

    [System.Serializable]
    public class SalvageGroup
    {
        public bool enabled = true;
        [Tooltip("Materials returned by salvaging a worn crude axe or crude pickaxe.")]
        public int crudeToolMaterials = 1;
        public string axeMaterialId = "stick";
        public string pickMaterialId = "stone";
        [Tooltip("Materials returned by salvaging a worn axe or pickaxe.")]
        public int metalToolMaterials = 2;
    }

    public SalvageGroup salvage = new SalvageGroup();

    [System.Serializable]
    public class WetClothingGroup
    {
        public bool enabled = true;
        [Tooltip("Wetness gained per game hour while standing in rain or a storm.")]
        public float wetPerHour = 1.5f;
        public float openAirDryPerHour = 0.25f;
        public float shelterDryPerHour = 1f;
        public float fireDryPerHour = 3f;
        public float fireRangeTiles = 3f;
        [Tooltip("Extra heat loss when fully soaked. 1 means heat is lost twice as fast.")]
        public float maxExtraHeatLoss = 1f;
        public float showAbove = 0.05f;
        public Vector2 labelPosition = new Vector2(20f, -390f);
    }

    public WetClothingGroup wetClothing = new WetClothingGroup();

    [System.Serializable]
    public class SpoilageGroup
    {
        public bool enabled = true;
        public string[] perishableIds = new string[] { "rawmeat", "cookedmeat", "berries", "bread", "turnip", "heartyMeal" };
        public float rawMeatDays = 1f;
        public float berriesDays = 2f;
        public float cookedFoodDays = 3f;
        [Tooltip("Chance from 0 to 1 that eating spoiled food causes illness.")]
        public float illnessChance = 0.7f;
    }

    public SpoilageGroup spoilage = new SpoilageGroup();

    [System.Serializable]
    public class DryingRackGroup
    {
        public bool enabled = true;
        [Tooltip("Game hours before hung meat or berries are dry.")]
        public float dryHours = 12f;
        public int capacity = 4;
        public string driedMeatId = "driedmeat";
        public int driedMeatHunger = 18;
    }

    public DryingRackGroup dryingRack = new DryingRackGroup();

    [System.Serializable]
    public class TrapsGroup
    {
        public bool enabled = true;
        public float placeRangeTiles = 4f;
        public float collectRangeTiles = 1.4f;
        public float checkSeconds = 0.25f;
        public float snareRadiusTiles = 0.6f;
        public int snareMeat = 1;
        public float caltropRadiusTiles = 0.7f;
        [Tooltip("Enemy speed while standing on caltrops. 0.4 means 40% speed.")]
        public float caltropSpeedMultiplier = 0.4f;
        public int caltropUses = 20;
    }

    public TrapsGroup traps = new TrapsGroup();

    [System.Serializable]
    public class AbandonedCampsGroup
    {
        public bool enabled = true;
        public int campsPer32Chunks = 6;
        public float minSpacingTiles = 40f;
        public float edgeClearanceTiles = 4f;
        public float readRangeTiles = 1.6f;
    }

    public AbandonedCampsGroup abandonedCamps = new AbandonedCampsGroup();

    [System.Serializable]
    public class PlayerMarkersGroup
    {
        public bool enabled = true;
        public int maxMarkers = 30;
        public int maxLabelLength = 24;
        public float selectRadiusTiles = 3f;
        public Color markerColor = new Color(0.95f, 0.78f, 0.25f, 1f);
    }

    public PlayerMarkersGroup playerMarkers = new PlayerMarkersGroup();

    [System.Serializable]
    public class QuickStoreGroup
    {
        public bool enabled = true;
        public KeyCode key = KeyCode.G;
        public float rangeTiles = 3f;
    }

    public QuickStoreGroup quickStore = new QuickStoreGroup();

    [System.Serializable]
    public class ForestOnlyGroup
    {
        [Tooltip("NPC routines and townsfolk, including the temporary settlement east of the starting point and residents of generated towns.")]
        public bool npcs = false;
        public bool generatedTowns = false;
        public bool contracts = false;
        [Tooltip("Trainers and tavern services.")]
        public bool townServices = false;
        [Tooltip("Stealing, town crates, notoriety and the status panel's N indicator.")]
        public bool notoriety = false;
        public bool abandonedCamps = false;
        [Tooltip("Placed towns, landmarks, roads and bridges in the world and their markers on the map.")]
        public bool worldPlacement = false;
    }

    [Header("Cozy Forest Art")]
    [Tooltip("Use Picasso's low-res cozy forest sprites, character and pixel-perfect camera. Off keeps the current art.")]
    public bool cozyForestArt = true;

    [Tooltip("Use the cozy status HUD, inventory, crafting, hotbar and container art. Off keeps the approved wood and iron InventoryUI art and 48 px cells while the world stays cozy. Needs Cozy Forest Art.")]
    public bool cozyUI = true;

    [Tooltip("Cozy UI grid cell size in screen pixels: 60 (3x, 48px icons) or 40 (2x compact, 32px icons). Falls back to 40 when needed to fit on 1280x720.")]
    public int cozyUICellSize = 60;
    [Tooltip("Cozy forest camera zoom: 4 or 5. 4 is an exact 4x zoom at 1080p.")]
    public int cozyForestZoom = 4;
    [Tooltip("Chance from 0 to 1 of animated shimmer on each pond or lake water tile.")]
    public float cozyWaterShimmerDensity = 0.06f;
    [Tooltip("Chance from 0 to 1 of a lilypad or reeds on each tile along a water edge.")]
    public float cozyShoreDecorationDensity = 0.10f;
    [Tooltip("Chance from 0 to 1 that a tree has a leaf pile or tall grass near it.")]
    public float cozyTreeDecorationDensity = 0.30f;

    [Header("Forest Only")]
    public ForestOnlyGroup forestOnly = new ForestOnlyGroup();

    static readonly ForestOnlyGroup defaultForestOnly = new ForestOnlyGroup();
    public static ForestOnlyGroup ForestOnly
    {
        get
        {
            YardTuning t = Current;
            return t != null && t.forestOnly != null ? t.forestOnly : defaultForestOnly;
        }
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
