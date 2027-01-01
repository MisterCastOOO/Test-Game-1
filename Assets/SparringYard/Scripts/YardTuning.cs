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
    public class CoinsGroup
    {
        [Tooltip("Copper coins the player starts a new game with. 0 means none. Given as the fewest coins, so 25 gives 2 silver and 5 copper.")]
        public int startingCoins = 0;

        [Tooltip("How many copper coins make 1 silver coin.")]
        public int copperPerSilver = 10;

        [Tooltip("How many silver coins make 1 gold coin.")]
        public int silverPerGold = 10;

        [Tooltip("Temporary test supply. Copper coins in the copper pile near the starting spot. 0 removes that pile.")]
        public int testCopper = 20;

        [Tooltip("Temporary test supply. Silver coins in the silver pile near the starting spot. 0 removes that pile.")]
        public int testSilver = 3;

        [Tooltip("Temporary test supply. Gold coins in the gold pile near the starting spot. 0 removes that pile.")]
        public int testGold = 1;

        [Tooltip("Position of the copper test pile, in tiles from the starting spot. X is right, Y is up.")]
        public Vector2 copperPileTiles = new Vector2(-0.8f, -2.7f);

        [Tooltip("Position of the silver test pile, in tiles from the starting spot. X is right, Y is up.")]
        public Vector2 silverPileTiles = new Vector2(0.2f, -2.9f);

        [Tooltip("Position of the gold test pile, in tiles from the starting spot. X is right, Y is up.")]
        public Vector2 goldPileTiles = new Vector2(1.2f, -2.6f);
    }

    [System.Serializable]
    public class MerchantGroup
    {
        [Tooltip("Where the test merchant stands, in tiles from the starting spot. X is right, Y is up.")]
        public Vector2 offsetTiles = new Vector2(4.2f, 0.8f);

        [Tooltip("How close the player must be to trade with E, in tiles.")]
        public float interactRangeTiles = 1.4f;

        [Tooltip("Copper value the merchant can spend buying goods during one visit. Refilled each time the trade window opens.")]
        public int purse = 60;

        [Tooltip("Copper value the merchant charges for one Bread.")]
        public int sellBread = 6;
        [Tooltip("Copper value the merchant charges for one Water skin.")]
        public int sellWaterSkin = 10;
        [Tooltip("Copper value the merchant charges for one Health potion.")]
        public int sellHealthPotion = 15;
        [Tooltip("Copper value the merchant charges for one Fire starter.")]
        public int sellFireStarter = 8;
        [Tooltip("Copper value the merchant charges for one Twig.")]
        public int sellTwig = 1;
        [Tooltip("Copper value the merchant charges for one Thatch.")]
        public int sellThatch = 2;

        [Tooltip("Copper value the merchant pays for one Log.")]
        public int buyLog = 2;
        [Tooltip("Copper value the merchant pays for one Stone.")]
        public int buyStone = 1;
        [Tooltip("Copper value the merchant pays for one Flint.")]
        public int buyFlint = 2;
        [Tooltip("Copper value the merchant pays for each group of twigs set by Buy Twig Count.")]
        public int buyTwig = 1;
        [Tooltip("How many twigs the merchant buys for the Buy Twig price. 2 means 1 copper for every 2 twigs.")]
        public int buyTwigCount = 2;
        [Tooltip("Copper value the merchant pays for one Thatch.")]
        public int buyThatch = 1;
    }

    public SurvivalGroup survival = new SurvivalGroup();
    public ConsumablesGroup consumables = new ConsumablesGroup();
    public CombatGroup combat = new CombatGroup();
    public MovementGroup movement = new MovementGroup();
    public GatheringGroup gathering = new GatheringGroup();
    public FireGroup fire = new FireGroup();
    public CraftingGroup crafting = new CraftingGroup();
    public TimeGroup time = new TimeGroup();
    public CoinsGroup coins = new CoinsGroup();
    public MerchantGroup merchant = new MerchantGroup();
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
