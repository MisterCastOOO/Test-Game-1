using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class YardSave
{
    public const string MenuScene = "MainMenu";
    public const string YardScene = "SampleScene";
    public const int CurrentVersion = 2;

    // Set by YardMainMenu.ContinueGame before loading SampleScene.
    public static bool PendingLoad;
    static string savedCreated;
    static bool readWarningLogged;
    static bool writeWarningLogged;
    public static bool LoadFailed;

    [Serializable]
    public class SlotItem
    {
        public int slot;
        public string id;
        public int count;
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
    public class Slot
    {
        public int version = CurrentVersion;
        public string created;
        public float volume = 1f;
        public float minutes = 360f;
        public float health = 100f;
        public float thirst = 50f;
        public float hunger = 100f;

        public bool hasPlayerPos;
        public float playerX;
        public float playerY;

        public bool hasPack;
        public List<SlotItem> bag = new List<SlotItem>();
        public List<SlotItem> hot = new List<SlotItem>();
        public string weaponId;
        public int weaponCount;
        public string armorId;
        public int armorCount;
        public int selectedHot;
        // A cursor item that could not fit into the pack is kept here.
        public string heldId;
        public int heldCount;

        public bool hasChest;
        public List<SlotItem> chest = new List<SlotItem>();

        public bool hasWorld;
        public List<CampData> campfires = new List<CampData>();
        public List<TreeData> trees = new List<TreeData>();
        public List<int> brokenBushes = new List<int>();
        public List<int> brokenBoulders = new List<int>();
        public List<int> takenPickups = new List<int>();
    }

    public static bool InMenu()
    {
        return SceneManager.GetActiveScene().name == MenuScene;
    }

    public static string FilePath
    {
        get { return Path.Combine(Application.persistentDataPath, "sparring-yard-save.json"); }
    }

    public static bool HasSave()
    {
        Slot slot;
        return TryRead(out slot);
    }

    public static void ApplyVolume()
    {
        if (!PlayerPrefs.HasKey("yard-volume")) return;
        AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat("yard-volume"));
    }

    public static void SetVolume(float volume)
    {
        volume = Mathf.Clamp01(volume);
        AudioListener.volume = volume;
        PlayerPrefs.SetFloat("yard-volume", volume);
        PlayerPrefs.Save();
    }

    public static float Volume()
    {
        return PlayerPrefs.HasKey("yard-volume") ? PlayerPrefs.GetFloat("yard-volume") : 1f;
    }

    // One slot. A new game replaces whatever was saved before.
    public static bool CreateNew()
    {
        PendingLoad = false;
        var slot = new Slot();
        YardTuning table = YardTuning.Current;
        slot.version = CurrentVersion;
        slot.minutes = table.time.startHour * 60f;
        slot.health = table.survival.maxHealth;
        slot.thirst = table.survival.startThirst;
        slot.hunger = table.survival.startHunger;
        slot.created = DateTime.UtcNow.ToString("o");
        slot.volume = Volume();
        if (!WriteSlot(slot)) return false;
        savedCreated = slot.created;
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

        YardChest chest = UnityEngine.Object.FindObjectOfType<YardChest>();
        if (chest != null)
        {
            slot.hasChest = true;
            slot.chest = chest.CaptureLoot();
        }

        slot.hasWorld = true;
        YardCamp[] camps = UnityEngine.Object.FindObjectsOfType<YardCamp>();
        for (int i = 0; i < camps.Length; i++)
        {
            if (camps[i] != null) slot.campfires.Add(camps[i].Capture());
        }

        YardScatter scatter = UnityEngine.Object.FindObjectOfType<YardScatter>();
        if (scatter != null) scatter.CaptureWorld(slot);

        return WriteSlot(slot);
    }

    public static bool LoadIntoScene()
    {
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

        if (slot.hasChest)
        {
            YardChest chest = UnityEngine.Object.FindObjectOfType<YardChest>();
            if (chest != null) chest.RestoreLoot(slot.chest);
        }

        if (slot.hasWorld)
        {
            YardScatter scatter = UnityEngine.Object.FindObjectOfType<YardScatter>();
            if (scatter != null) scatter.RestoreWorld(slot);

            YardCamp[] existing = UnityEngine.Object.FindObjectsOfType<YardCamp>();
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null) UnityEngine.Object.Destroy(existing[i].gameObject);
            }
            if (slot.campfires != null)
            {
                for (int i = 0; i < slot.campfires.Count; i++)
                {
                    if (slot.campfires[i] != null) YardCamp.Restore(slot.campfires[i], minutes);
                }
            }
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
                // Keep the existing file instead of overwriting it with a fresh or partial yard.
                YardSave.LoadFailed = true;
                return;
            }
        }
        ready = true;
        autosaveTimer = 0f;
    }

    void Update()
    {
        if (!ready) return;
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
