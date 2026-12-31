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
                case "sword": kg = swordKg; break;
                case "axe": kg = axeKg; break;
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

    public SurvivalGroup survival = new SurvivalGroup();
    public ConsumablesGroup consumables = new ConsumablesGroup();
    public CombatGroup combat = new CombatGroup();
    public MovementGroup movement = new MovementGroup();
    public CarryWeightGroup carryWeight = new CarryWeightGroup();
    public GatheringGroup gathering = new GatheringGroup();
    public FireGroup fire = new FireGroup();
    public CraftingGroup crafting = new CraftingGroup();
    public TimeGroup time = new TimeGroup();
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
