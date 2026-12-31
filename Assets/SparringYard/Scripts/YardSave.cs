using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class YardSave
{
    public const string MenuScene = "MainMenu";
    public const string YardScene = "SampleScene";

    [Serializable]
    class Slot
    {
        public int version = 1;
        public string created;
        public float volume = 1f;
        public float minutes = 360f;
        public float health = 100f;
        public float thirst = 50f;
        public float hunger = 100f;
    }

    public static bool InMenu()
    {
        return SceneManager.GetActiveScene().name == MenuScene;
    }

    public static string FilePath
    {
        get { return Path.Combine(Application.persistentDataPath, "sparring-yard-save.json"); }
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
    public static void CreateNew()
    {
        var slot = new Slot();
        // New-game defaults come from the tuning table. The saved fields stay the same.
        YardTuning table = YardTuning.Current;
        slot.minutes = table.time.startHour * 60f;
        slot.health = table.survival.maxHealth;
        slot.thirst = table.survival.startThirst;
        slot.hunger = table.survival.startHunger;
        slot.created = DateTime.UtcNow.ToString("o");
        slot.volume = Volume();
        Directory.CreateDirectory(Application.persistentDataPath);
        File.WriteAllText(FilePath, JsonUtility.ToJson(slot, true));
        Debug.Log("New save written to " + FilePath);
    }
}
