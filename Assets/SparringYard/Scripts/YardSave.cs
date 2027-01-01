using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class YardSave
{
    public const string MenuScene = "MainMenu";
    public const string YardScene = "SampleScene";
    public const int CurrentVersion = 4;

    // Set by YardMainMenu.ContinueGame before loading SampleScene.
    public static bool PendingLoad;
    static string savedCreated;
    static bool readWarningLogged;
    static bool writeWarningLogged;
    public static bool LoadFailed;
    static bool pendingNewWorld;
    static int pendingNewSeed;

    public static bool TakeNewWorld(out int seed)
    {
        seed = pendingNewSeed;
        bool had = pendingNewWorld;
        pendingNewWorld = false;
        return had;
    }

    public static void ResolveWorldSeed(Slot slot, out int seed, out int generatorVersion)
    {
        generatorVersion = YardWorldGen.LegacyGenerator;
        if (slot != null && slot.generatorVersion == YardWorldGen.BiomeGenerator
            && (slot.hasWorldSeed || slot.worldSeed != 0))
            generatorVersion = YardWorldGen.BiomeGenerator;
        if (slot != null && (slot.worldSeed != 0 || (slot.hasWorldSeed && generatorVersion == YardWorldGen.BiomeGenerator)))
            seed = slot.worldSeed;
        else
            seed = YardWorldGen.LegacySeed;
    }

    public static int RollWorldSeed(int previous, bool hasPrevious)
    {
        int seed;
        do
        {
            byte[] bytes = Guid.NewGuid().ToByteArray();
            seed = (int)(BitConverter.ToUInt32(bytes, 0) % 999999999u) + 1;
        } while (hasPrevious && seed == previous);
        return seed;
    }

    public static bool PeekNewWorld(out int seed)
    {
        seed = pendingNewSeed;
        return pendingNewWorld;
    }

    public static bool SavedWorldSeed(out int seed)
    {
        seed = YardWorldGen.LegacySeed;
        Slot slot;
        if (!TryRead(out slot)) return false;
        int generator;
        ResolveWorldSeed(slot, out seed, out generator);
        return true;
    }

    [Serializable]
    public class PlayerMarkerData
    {
        public float x;
        public float y;
        public string label;
    }

    [Serializable]
    public class TrapData
    {
        public string kind;
        public float x;
        public float y;
        public bool sprung;
        public int usesLeft;
    }

    [Serializable]
    public class GridItemData
    {
        public string id;
        public int count;
        public int x;
        public int y;
        public bool rotated;
        public bool hasFill;
        public int fill;
        public bool hasDurability;
        public int durability;
    }

    [Serializable]
    public class EquipSlotData
    {
        public string slot;
        public string id;
        public int count;
        public bool hasFill;
        public int fill;
        public bool hasDurability;
        public int durability;
    }

    [System.Serializable]
    public class NpcRoutineData
    {
        public string npcId;
        public float x;
        public float y;
        public int activity;
        public float staggerMinutes;
        public bool hiddenAtHome;
        public bool hasRoutineState;
        public float routineMinutes;
        public bool atDestination;
        public float wanderX;
        public float wanderY;
        public float interruptLeft;
    }

    [Serializable]
    public class BodyInjuryData
    {
        public int part;
        public bool cut;
        public float bleedAcc;
        public bool bruise;
        public float bruiseLeft;
        public bool fracture;
        public bool splinted;
        public float fractureLeft;
    }

    [Serializable]
    public class SlotItem
    {
        public int slot;
        public string id;
        public int count;
        public bool hasFill;
        public int fill;
        public bool hasDurability;
        public int durability;
    }

    [Serializable]
    public class PlacedBenchData
    {
        public float x;
        public float y;
    }

    [Serializable]
    public class PlacedChestData
    {
        public float x;
        public float y;
        public List<SlotItem> items = new List<SlotItem>();
    }

    [Serializable]
    public class CampData
    {
        public float x;
        public float y;
        public int stage;
        public float burnLeft;
        public bool fed;
        public string fuelId;
        public int fuelN;
        public string inId;
        public int inN;
        public string outId;
        public int outN;
        public float cookDone;
        public string cookId;
        // Missing in saves from before campfires started with their own fuel.
        public bool hasFuelState;
        public float fuelBarFull;
        public float fuelSavedAt;
        // A rewound clock can leave the saved fuel time below zero.
        public bool fuelSavedBeforeZero;
    }

    [Serializable]
    public class TreeData
    {
        public int id;
        public int state; // 1 = felled (trunk + stump), 2 = cleared (stump only)
        public bool fallLeft;
        public int logsLeft;
    }

    [Serializable]
    public class DropData
    {
        public string id;
        public string spritePath;
        public float lengthTiles = 0.5f;
        public float x;
        public float y;
        public int count = 1;
        public bool hasDurability;
        public int durability;

        // Additive fields for items the player drops. Old saves default to the original pickup behavior.
        public bool droppedByPlayer;
        public bool hasDropFill;
        public int dropFill = -1;
        public bool waitForPlayerLeave;
    }

    [Serializable]
    public class AnimalData
    {
        public int id;
        public int kind; // 0 = rabbit, 1 = deer
        public float x;
        public float y;
        public float homeX;
        public float homeY;
        public int health;
        public bool dead;
        public float diedAt;
    }

    [Serializable]
    public class AreaEnemyData
    {
        public int kind;
        public float x;
        public float y;
        public float homeX;
        public float homeY;
        public int health;
        public bool dead;
        public float diedAt;

        [NonSerialized] public YardActor view;

        public AreaEnemyData Copy()
        {
            return new AreaEnemyData
            {
                kind = kind, x = x, y = y, homeX = homeX, homeY = homeY,
                health = health, dead = dead, diedAt = diedAt
            };
        }
    }

    [Serializable]
    public class FarmPlotData
    {
        public float x;
        public float y;
        public string cropId;
        public float growthMinutes;
        public float waterLeftMinutes;
        public float lastGameMinutes;
    }

    [Serializable]
    public class BuildPieceData
    {
        public float x;
        public float y;
        public int kind;
        public bool isOpen;
        public List<SlotItem> chestItems = new List<SlotItem>();
        public string rackItem;
        public int rackCount;
        public float rackProgress;
    }

    [Serializable]
    public class LocationData
    {
        public string id;
        public string type;
        public string label;
        public float x;
        public float y;
        public float radius;
    }

    [Serializable]
    public class ChunkData
    {
        public int cx;
        public int cy;
        public List<TreeData> trees = new List<TreeData>();
        public List<int> brokenBushes = new List<int>();
        public List<int> brokenBoulders = new List<int>();
        public List<int> takenPickups = new List<int>();
        public List<CampData> campfires = new List<CampData>();
        public List<DropData> drops = new List<DropData>();
        public List<AnimalData> animals = new List<AnimalData>();
        public bool areaSpawnsPlanned;
        public List<AreaEnemyData> areaEnemies = new List<AreaEnemyData>();
        public List<FarmPlotData> farmPlots = new List<FarmPlotData>();
        public List<BuildPieceData> buildPieces = new List<BuildPieceData>();

        public bool HasChanges()
        {
            return (trees != null && trees.Count > 0)
                || (brokenBushes != null && brokenBushes.Count > 0)
                || (brokenBoulders != null && brokenBoulders.Count > 0)
                || (takenPickups != null && takenPickups.Count > 0)
                || (campfires != null && campfires.Count > 0)
                || (drops != null && drops.Count > 0)
                || (animals != null && animals.Count > 0)
                || areaSpawnsPlanned
                || (areaEnemies != null && areaEnemies.Count > 0)
                || (farmPlots != null && farmPlots.Count > 0)
                || (buildPieces != null && buildPieces.Count > 0);
        }
    }

    // One chunk's explored fog cells, packed 8 cells per byte and written as base64.
    [System.Serializable]
    public class MapFogData
    {
        public int cx;
        public int cy;
        public string bits;
    }

    [System.Serializable]
    public class MapMarkerData
    {
        public string id;
        public float x;
        public float y;
        public string icon;
    }

    // A lootable enemy body (card/loot-bodies).
    [Serializable]
    public class BodyData
    {
        public string kind;
        public float x;
        public float y;
        public bool skeletonCorpse;
        public List<GridItemData> items = new List<GridItemData>();
    }

    public class Slot
    {
        public int version = CurrentVersion;
        public string created;
        public float volume = 1f;
        public float minutes = 360f;
        public bool hasWeather;
        public int weatherKind;
        public int weatherHighestSlot = -1;
        public float health = 100f;
        public float thirst = 50f;
        public float hunger = 100f;
        public bool hasWarmth;
        public float warmth = 100f;
        public bool hasCleanliness;
        public float cleanliness = 100f;
        public float illnessMinutesLeft;
        public int lastCleanCheckDay;
        public bool hasMentalState;
        public float mentalState = 100f;

        public bool hasMana;
        public float mana = 100f;
        public bool manaUnlocked;

        public bool hasBodyInjuries;
        public List<BodyInjuryData> bodyInjuries = new List<BodyInjuryData>();

        // Legacy generic wound fields supported for migration if present in older saves.
        public bool legacyCut;
        public bool legacyBruise;
        public bool legacyFracture;
        public bool legacySplinted;
        public float legacyBruiseLeft;
        public float legacyFractureLeft;

        public bool hasPlayerPos;
        public float playerX;
        public float playerY;

        public bool hasPack;
        public List<SlotItem> bag = new List<SlotItem>();
        public List<SlotItem> hot = new List<SlotItem>();
        public string weaponId;
        public int weaponCount;
        public bool hasWeaponDurability;
        public int weaponDurability;
        public string armorId;
        public int armorCount;
        public int selectedHot;
        // A cursor item that could not fit into the pack is kept here.
        public string heldId;
        public int heldCount;
        public bool hasHeldFill;
        public int heldFill;
        public bool hasHeldDurability;
        public int heldDurability;

        public bool hasChest;
        public List<SlotItem> chest = new List<SlotItem>();
        public List<PlacedBenchData> placedWorkbenches = new List<PlacedBenchData>();
        public List<PlacedChestData> placedChests = new List<PlacedChestData>();

        // Legacy v2 single-yard world fields (kept for migrating old saves gracefully).
        public bool hasWorld;
        public List<CampData> campfires = new List<CampData>();
        public List<TreeData> trees = new List<TreeData>();
        public List<int> brokenBushes = new List<int>();
        public List<int> brokenBoulders = new List<int>();
        public List<int> takenPickups = new List<int>();

        // v3 chunk-streamed open world fields.
        public int worldSeed;
        public bool hasWorldSeed;
        // 0 = original forest-only generator, used by saves from before seeded biomes.
        public int generatorVersion;
        public bool hasWeaponSkills;
        public int[] weaponSkillLevels;
        public int[] weaponSkillXps;
        public List<string> learnedRecipes = new List<string>();
        public List<PlayerMarkerData> playerMapMarkers = new List<PlayerMarkerData>();
        public List<string> readCampNotes = new List<string>();
        public List<TrapData> traps = new List<TrapData>();
        public float wetness;
        public string pinnedRecipe;
        public float notoriety;
        public List<string> emptiedTownContainers = new List<string>();
        public int farmWaterCharges;
        public bool hasRespawnBed;
        public float respawnBedX;
        public float respawnBedY;
        public bool useBedRespawn;
        public bool hasCharacter;
        public string charPreset;
        public string charSpawnArea;
        public string charOpeningStory;
        public bool charIsWilderness;
        public int[] charSkillLevels;
        public List<string> charTraits = new List<string>();
        public bool hasSkills;
        public int[] skillLevels;
        public int[] skillXps;

        public List<NpcRoutineData> npcRoutines = new List<NpcRoutineData>();
        public List<YardContracts.ContractData> contracts = new List<YardContracts.ContractData>();
        public List<string> contractTowns = new List<string>();
        public bool hasCharacterStart;
        public Vector2 characterStart;

        public bool hasNpcTown;
        public float npcTownX;
        public float npcTownY;
        public bool hasChunks;
        public List<ChunkData> chunks = new List<ChunkData>();

        // World index of placed settlements and landmarks.
        public int layoutSeed;
        public bool hasWorldIndex;
        public int placementWorldSizeChunks;
        public List<LocationData> locations = new List<LocationData>();

        // Version 4: world map fog of war and revealed map locations.
        public bool hasMap;
        public int mapFogChunkTiles;
        public float mapFogCellTiles;
        public List<MapFogData> mapFog = new List<MapFogData>();
        public List<MapMarkerData> mapMarkers = new List<MapMarkerData>();

        // v4 Stoneshard-style grid inventory and equipment slots.
        public bool hasGridPack;
        // True when the hotbar is stored as row 0 of gridBag.
        public bool unifiedHotbar;
        public List<GridItemData> gridBag = new List<GridItemData>();
        public List<EquipSlotData> equip = new List<EquipSlotData>();
        public bool heldRotated;
        public bool hasGridChest;
        public List<GridItemData> gridChest = new List<GridItemData>();

        // Sneaking (card/sneaking). Missing in older saves, which load as not sneaking.
        public bool sneaking;
        // Lootable enemy bodies (card/loot-bodies). Missing in older saves, which load with no bodies.
        public List<BodyData> bodies = new List<BodyData>();

    }

    public static bool InMenu()
    {
        return SceneManager.GetActiveScene().name == MenuScene;
    }

    static bool isolatedSave;
    public static bool IsIsolatedSave { get { return isolatedSave; } }

    // Autoplay and tests stay on a separate save, including later autosaves,
    // until the player returns to the main menu or starts a normal game there.
    public static void UseIsolatedSave() { isolatedSave = true; }
    public static void UsePlayerSave() { isolatedSave = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSaveIsolation() { isolatedSave = false; }

    public static string FilePath
    {
        get
        {
            YardSaveMigration.Ensure();
            return Path.Combine(Application.persistentDataPath,
                isolatedSave ? "sparring-yard-save-autoplay.json" : "sparring-yard-save.json");
        }
    }

    public static bool HasSave()
    {
        Slot slot;
        return TryRead(out slot);
    }

    public static void ApplyVolume()
    {
        YardSaveMigration.Ensure();
        if (!PlayerPrefs.HasKey("yard-volume")) return;
        AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat("yard-volume"));
    }

    public static void SetVolume(float volume)
    {
        YardSaveMigration.Ensure();
        volume = Mathf.Clamp01(volume);
        AudioListener.volume = volume;
        PlayerPrefs.SetFloat("yard-volume", volume);
        PlayerPrefs.Save();
    }

    public static float Volume()
    {
        YardSaveMigration.Ensure();
        return PlayerPrefs.HasKey("yard-volume") ? PlayerPrefs.GetFloat("yard-volume") : 1f;
    }

    // One slot. A new game replaces whatever was saved before.
    public static bool CreateNew()
    {
        return CreateNew(null);
    }

    // Blank text rolls a new seed. Numbers are used directly; other text is hashed.
    public static bool CreateNew(string enteredSeed)
    {
        return CreateNew(enteredSeed, null);
    }

    public static bool CreateNew(string enteredSeed, YardCharacterData.Choice character)
    {
        PendingLoad = false;
        var slot = new Slot();
        YardTuning table = YardTuning.Current;
        slot.version = CurrentVersion;
        slot.minutes = table.time.startHour * 60f;
        slot.health = table.survival.maxHealth;
        slot.thirst = table.survival.startThirst;
        slot.hunger = table.survival.startHunger;
        if (character != null)
        {
            slot.hasCharacter = true;
            slot.charPreset = character.presetId;
            slot.charSpawnArea = character.spawnAreaId;
            slot.charOpeningStory = character.openingStory;
            slot.charIsWilderness = character.isWilderness;
            slot.charSkillLevels = character.skillLevels != null ? (int[])character.skillLevels.Clone() : new int[4];
            slot.charTraits = character.traits != null ? new List<string>(character.traits) : new List<string>();
            slot.hasSkills = true;
            slot.skillLevels = (int[])slot.charSkillLevels.Clone();
            slot.skillXps = new int[4];
        }
        int seed;
        if (!YardWorldGen.TryParseSeed(enteredSeed, out seed))
        {
            int previous;
            bool hadPrevious = SavedWorldSeed(out previous);
            seed = RollWorldSeed(previous, hadPrevious);
        }
        slot.worldSeed = seed;
        slot.hasWorldSeed = true;
        slot.generatorVersion = YardWorldGen.BiomeGenerator;
        slot.created = DateTime.UtcNow.ToString("o");
        slot.volume = Volume();
        if (!WriteSlot(slot)) return false;
        if (character != null) YardCharacterData.SetPendingNew(character);
        else YardCharacterData.Clear();
        savedCreated = slot.created;
        YardFarmPlot.WaterChargesLeft = 0;
        YardDeath.RestoreRespawnBed(null);
        pendingNewWorld = true;
        pendingNewSeed = seed;
        LoadFailed = false;
        Debug.Log("New save written to " + FilePath);
        return true;
    }

    public static bool IsYard()
    {
        return SceneManager.GetActiveScene().name == YardScene;
    }

    public static bool SaveCurrent()
    {
        // Never write from the main menu or after a Continue load failed.
        if (!IsYard() || LoadFailed || PendingLoad) return false;
        try
        {
            return SaveYard();
        }
        catch (Exception ex)
        {
            WarnWrite(ex.Message);
            return false;
        }
    }

    static bool SaveYard()
    {
        TopDownWalker player = UnityEngine.Object.FindObjectOfType<TopDownWalker>();
        if (player == null) return false;

        string created = savedCreated;
        if (string.IsNullOrEmpty(created))
        {
            Slot previous;
            created = TryRead(out previous) && !string.IsNullOrEmpty(previous.created)
                ? previous.created
                : DateTime.UtcNow.ToString("o");
            savedCreated = created;
        }

        var slot = new Slot();
        slot.version = CurrentVersion;
        slot.created = created;
        slot.volume = Volume();

        YardTime time = YardTime.Current;
        slot.minutes = time != null ? time.GameMinutes : YardTuning.Current.time.startHour * 60f;
        slot.health = player.ExactHealth;
        slot.thirst = time != null ? YardTime.Get("thirst") : player.Thirst;
        slot.hunger = time != null ? YardTime.Get("hunger") : player.Hunger;

        slot.hasPlayerPos = true;
        slot.playerX = player.transform.position.x;
        slot.playerY = player.transform.position.y;

        YardPack pack = UnityEngine.Object.FindObjectOfType<YardPack>();
        if (pack != null)
        {
            slot.hasPack = true;
            pack.CapturePack(slot);
        }

        YardChest chest = YardChest.Starter();
        if (chest != null)
        {
            slot.hasChest = true;
            slot.chest = chest.CaptureLoot();
            chest.CaptureGridLoot(slot);
        YardWeaponSkills.Export(out slot.weaponSkillLevels, out slot.weaponSkillXps);
        slot.hasWeaponSkills = true;
        slot.learnedRecipes = YardKnownRecipes.Capture();
        YardNotoriety.Capture(slot);
        slot.pinnedRecipe = YardCraft.PinnedRecipe;
        YardTraps.Capture(slot);
        YardAbandonedCamps.Capture(slot);
        YardPlayerMapMarkers.Capture(slot);
        slot.wetness = YardWetClothing.Wetness;
        }
        slot.farmWaterCharges = YardFarmPlot.WaterChargesLeft;
        YardDeath.CaptureRespawnBed(slot);
        YardSkills.Export(out slot.skillLevels, out slot.skillXps);
        slot.hasSkills = true;
        if (YardCharacterData.Active != null)
        {
            slot.hasCharacter = true;
            slot.charPreset = YardCharacterData.Active.presetId;
            slot.charSpawnArea = YardCharacterData.Active.spawnAreaId;
            slot.charOpeningStory = YardCharacterData.Active.openingStory;
            slot.charIsWilderness = YardCharacterData.Active.isWilderness;
            slot.charSkillLevels = YardCharacterData.Active.skillLevels != null ? (int[])YardCharacterData.Active.skillLevels.Clone() : new int[4];
            slot.charTraits = YardCharacterData.Active.traits != null ? new List<string>(YardCharacterData.Active.traits) : new List<string>();
        }


        YardRoutineTown.CaptureTown(slot);
        YardContracts.Capture(slot);
        slot.placedWorkbenches = YardWorkbench.CapturePlaced();
        slot.placedChests = YardChest.CapturePlaced();

        if (YardWeather.Current != null)
        {
            slot.hasWeather = true;
            slot.weatherKind = YardWeather.Current.CaptureKind();
            slot.weatherHighestSlot = YardWeather.Current.CaptureHighestSlot();
        }
        if (YardWarmth.Current != null)
        {
            slot.hasWarmth = true;
            slot.warmth = YardWarmth.Current.Value;
        }
        if (YardClean.Current != null)
        {
            slot.hasCleanliness = true;
            slot.cleanliness = YardClean.Current.Value;
            slot.illnessMinutesLeft = YardClean.Current.IllnessMinutesLeft;
            slot.lastCleanCheckDay = YardClean.Current.LastCheckedDay;
        }
        if (YardMind.Current != null)
        {
            slot.hasMentalState = true;
            slot.mentalState = YardMind.Current.Value;
        }
        if (YardMana.Current != null)
        {
            slot.hasMana = true;
            slot.mana = YardMana.Current.Value;
            slot.manaUnlocked = YardMana.Current.Unlocked;
        }
        if (YardWounds.Current != null)
        {
            YardWounds.Current.CaptureTo(slot);
        }
        if (YardChunks.Current != null)
        {
            YardChunks.Current.CaptureAllChunks(slot);
            // Arrows still flying are saved as ground arrows where they are.
            YardBow.AppendFlyingToSave(slot);
        }

        YardWorldMap.CaptureSave(slot);
        slot.sneaking = YardSneak.Capture();
        slot.bodies = YardLootBody.CaptureAll();

        KeepDisabledSystemData(slot);
        return WriteSlot(slot);
    }

    public static bool LoadIntoScene()
    {
        pendingNewWorld = false;
        Slot slot;
        if (!TryRead(out slot))
        {
            WarnRead("No readable save found at " + FilePath);
            return false;
        }

        savedCreated = slot.created;
        float minutes = slot.minutes >= 0f ? slot.minutes : YardTuning.Current.time.startHour * 60f;
        YardTime time = YardTime.Current;
        if (time != null) time.SetGameMinutes(minutes);

        TopDownWalker player = UnityEngine.Object.FindObjectOfType<TopDownWalker>();
        if (player != null)
        {
            player.RestoreState(
                slot.hasPlayerPos,
                new Vector2(slot.playerX, slot.playerY),
                slot.health,
                slot.thirst,
                slot.hunger,
                minutes);
        }

        if (slot.hasPack)
        {
            YardPack pack = UnityEngine.Object.FindObjectOfType<YardPack>();
            if (pack != null) pack.RestorePack(slot);
        }
        else if (!slot.hasCharacter)
        {
            // Keep the previous defaults for saves made before inventories were stored.
            YardPack pack = UnityEngine.Object.FindObjectOfType<YardPack>();
            if (pack != null) pack.ApplyDefaultStartingItems();
        }

        if (slot.hasChest)
        {
            YardChest chest = YardChest.Starter();
            if (chest != null) chest.RestoreFromSlot(slot);
        if (slot.hasWeaponSkills) YardWeaponSkills.Import(slot.weaponSkillLevels, slot.weaponSkillXps);
        else YardWeaponSkills.MigrateFromCombatOnce();
        YardKnownRecipes.Restore(slot.learnedRecipes);
        YardNotoriety.Restore(slot);
        YardCraft.SetPinned(slot.pinnedRecipe);
        YardTraps.Restore(slot);
        YardAbandonedCamps.Restore(slot);
        YardPlayerMapMarkers.Restore(slot);
        YardWetClothing.SetWetness(slot.wetness);
        }
        YardFarmPlot.WaterChargesLeft = Mathf.Max(0, slot.farmWaterCharges);
        YardDeath.RestoreRespawnBed(slot);
        if (slot.hasSkills) YardSkills.Import(slot.skillLevels, slot.skillXps);
        if (slot.hasCharacter)
        {
            YardCharacterData.RestoreSaved(new YardCharacterData.Choice
            {
                presetId = slot.charPreset,
                spawnAreaId = slot.charSpawnArea,
                openingStory = slot.charOpeningStory,
                isWilderness = slot.charIsWilderness,
                skillLevels = slot.charSkillLevels,
                traits = slot.charTraits
            });
        }
        else
        {
            YardCharacterData.Clear();
        }
        YardTuning.SurvivalGroup survival = YardTuning.Current.survival;
        YardTime.SetRate("hunger", (-100f / (survival.hungerEmptyHours * 60f)) * YardCharacterData.HungerDrainMultiplier());

        // Saves written before the first autosave may contain only the character choices.
        if (slot.hasCharacter && !slot.hasPack && YardCharacterData.Active != null)
        {
            YardCharacterData.SetPendingNew(YardCharacterData.Active);
            YardPack startingPack = UnityEngine.Object.FindObjectOfType<YardPack>();
            if (startingPack != null) startingPack.ApplyStartingCharacter();
            if (player != null)
            {
                if (slot.hasPlayerPos) YardCharacterData.MarkNewCharacterApplied();
                else player.ApplyStartingCharacterLocation(slot);
            }
            YardCharacterData.MarkPackApplied();
            if (slot.hasSkills) YardSkills.Import(slot.skillLevels, slot.skillXps);
        }

        YardWorkbench.RestorePlaced(slot.placedWorkbenches);
        YardChest.RestorePlaced(slot.placedChests);

        if (YardChunks.Current != null)
        {
            YardChunks.Current.RestoreFromSave(slot, minutes);
        }
        if (YardWeather.Current != null)
        {
            if (slot.hasWeather)
            {
                YardWeather.Current.SetSavedHighestSlot(slot.weatherHighestSlot);
                YardWeather.Current.RestoreKind(slot.weatherKind);
            }
            else YardWeather.Current.RefreshFromClock();
        }
        if (YardWarmth.Current != null)
        {
            if (slot.hasWarmth) YardWarmth.Current.SetValue(slot.warmth);
            else YardWarmth.Current.ResetToStart();
        }

        // Migrate saves from before version 4. The original fields are kept as they are;
        // the map starts unexplored except around the player, and the next save writes version 4.
        if (slot.version < 4 && !slot.hasMap)
        {
            slot.mapFog = new List<MapFogData>();
            slot.mapMarkers = new List<MapMarkerData>();
            slot.mapFogChunkTiles = 0;
            slot.mapFogCellTiles = 0f;
            Debug.Log("Save v" + slot.version + ": migrated to v4 world map with no previously explored fog.");
        }
        YardWorldMap.RestoreSave(slot);

        YardRoutineTown.RestoreTown(slot, minutes);
        YardContracts.Restore(slot);
        if (YardClean.Current != null)
        {
            if (slot.hasCleanliness) YardClean.Current.Restore(slot.cleanliness, slot.illnessMinutesLeft, slot.lastCleanCheckDay);
            else YardClean.Current.ResetToStart();
        }
        if (YardMind.Current != null)
        {
            if (slot.hasMentalState) YardMind.Current.SetValue(slot.mentalState);
            else YardMind.Current.ResetToStart();
        }
        if (YardMana.Current != null)
        {
            if (slot.hasMana) YardMana.Current.Restore(slot.mana, slot.manaUnlocked);
            else YardMana.Current.ResetToStart();
        }
        if (YardWounds.Current != null)
        {
            YardWounds.Current.RestoreFrom(slot);
        }

        YardSneak.Restore(slot.sneaking);

        YardLootBody.RestoreAll(slot.bodies);

        if (slot.hasPack)
        {
            YardPack overflowPack = UnityEngine.Object.FindObjectOfType<YardPack>();
            if (overflowPack != null) overflowPack.SpawnLoadedOverflow();
        }

        Debug.Log("Save loaded from " + FilePath + " (v" + slot.version + ")");
        return true;
    }

    static void WarnRead(string message)
    {
        if (readWarningLogged) return;
        readWarningLogged = true;
        Debug.LogWarning(message);
    }

    static void WarnWrite(string reason)
    {
        if (writeWarningLogged) return;
        writeWarningLogged = true;
        Debug.LogWarning("Could not write save to " + FilePath + ": " + reason);
    }

    // Disabled Forest Only systems keep their saved data so turning them back on restores it.
    static void KeepDisabledSystemData(Slot slot)
    {
        YardTuning.ForestOnlyGroup f = YardTuning.ForestOnly;
        if (f.npcs && f.generatedTowns && f.contracts && f.abandonedCamps && f.worldPlacement) return;
        Slot previous;
        if (!TryRead(out previous) || previous == null) return;
        if (!f.npcs)
        {
            slot.npcRoutines = previous.npcRoutines ?? new List<NpcRoutineData>();
            slot.hasNpcTown = previous.hasNpcTown;
            slot.npcTownX = previous.npcTownX;
            slot.npcTownY = previous.npcTownY;
        }
        else if (!f.generatedTowns && previous.npcRoutines != null)
        {
            if (slot.npcRoutines == null) slot.npcRoutines = new List<NpcRoutineData>();
            foreach (NpcRoutineData old in previous.npcRoutines)
            {
                if (old == null || string.IsNullOrEmpty(old.npcId)) continue;
                if (old.npcId == "npc_ada" || old.npcId == "npc_bram" || old.npcId == "npc_corin") continue;
                if (!slot.npcRoutines.Exists(n => n != null && n.npcId == old.npcId)) slot.npcRoutines.Add(old);
            }
        }
        if (!f.contracts)
        {
            slot.contracts = previous.contracts;
            slot.contractTowns = previous.contractTowns;
        }
        if (!f.abandonedCamps) slot.readCampNotes = previous.readCampNotes;
        if (!f.worldPlacement && previous.hasWorldIndex)
        {
            slot.layoutSeed = previous.layoutSeed;
            slot.hasWorldIndex = previous.hasWorldIndex;
            slot.placementWorldSizeChunks = previous.placementWorldSizeChunks;
            slot.locations = previous.locations;
        }
    }

    static bool TryRead(out Slot slot)
    {
        slot = null;
        try
        {
            if (!File.Exists(FilePath)) return false;
            string json = File.ReadAllText(FilePath);
            if (string.IsNullOrWhiteSpace(json)) return false;
            slot = JsonUtility.FromJson<Slot>(json);
            if (slot != null) readWarningLogged = false;
            return slot != null;
        }
        catch (Exception ex)
        {
            WarnRead("Could not read save at " + FilePath + ": " + ex.Message);
            slot = null;
            return false;
        }
    }

    static bool WriteSlot(Slot slot)
    {
        try
        {
            Directory.CreateDirectory(Application.persistentDataPath);
            File.WriteAllText(FilePath, JsonUtility.ToJson(slot, true));
            writeWarningLogged = false;
            return true;
        }
        catch (Exception ex)
        {
            WarnWrite(ex.Message);
            return false;
        }
    }
}

// Runs after all gameplay Start() methods so world objects and the chest are placed
// around the player's origin before a Continue load moves the player and restores state.
[DefaultExecutionOrder(500)]
public class YardSaveRunner : MonoBehaviour
{
    bool ready;
    bool saveInitialCharacter;
    float autosaveTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        YardSave.LoadFailed = false;
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == YardSave.MenuScene) YardSave.UsePlayerSave();
        if (scene.name != YardSave.YardScene) return;
        if (UnityEngine.Object.FindObjectOfType<YardSaveRunner>() != null) return;
        var go = new GameObject("YardSaveRunner");
        go.AddComponent<YardSaveRunner>();
    }

    void Start()
    {
        if (YardSave.PendingLoad)
        {
            YardSave.PendingLoad = false;
            bool loaded = false;
            try
            {
                loaded = YardSave.LoadIntoScene();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Could not restore save: " + ex.Message);
            }
            if (!loaded)
            {
                // Keep the existing file instead of overwriting it with a fresh or partial yard,
                // but still stream chunks so the player isn't left in an empty scene.
                YardSave.LoadFailed = true;
                if (YardChunks.Current != null) YardChunks.Current.EnsureStarted();
                return;
            }
        }
        else
        {
            if (YardChunks.Current != null) YardChunks.Current.EnsureStarted();
            saveInitialCharacter = YardCharacterData.Active != null;
        }
        ready = true;
        autosaveTimer = 0f;
    }

    void Update()
    {
        if (!ready) return;
        // Persist the chosen gear and safe spawn point before the first autosave interval.
        if (saveInitialCharacter)
        {
            saveInitialCharacter = false;
            SaveNow();
        }
        YardTuning tuning = YardTuning.Current;
        float interval = tuning.save != null ? tuning.save.autosaveSeconds : 60f;
        if (interval <= 0f) return;
        autosaveTimer += Time.unscaledDeltaTime;
        if (autosaveTimer >= interval) SaveNow();
    }

    void OnApplicationQuit()
    {
        if (ready) SaveNow();
    }

    void OnApplicationPause(bool paused)
    {
        if (ready && paused) SaveNow();
    }

    // No save on focus loss: clicking between the Game view and other Unity
    // panels changes focus constantly, and each save writes the whole yard to disk.

    void SaveNow()
    {
        if (!YardSave.IsYard() || gameObject.scene.name != YardSave.YardScene) return;
        // Reset the timers whether or not the save succeeded, so a failed save
        // waits for the next interval instead of retrying every frame.
        autosaveTimer = 0f;
        YardSave.SaveCurrent();
    }
}
