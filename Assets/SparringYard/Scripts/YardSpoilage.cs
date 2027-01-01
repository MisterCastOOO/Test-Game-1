using UnityEngine;

// Food spoilage. Perishable food ages with game time. Age is stored in the item's
// durability field, which food does not otherwise use, so existing saves keep it.
// Eating spoiled food can cause the existing illness.
public class YardSpoilage : MonoBehaviour
{
    public static YardTuning.SpoilageGroup T
    {
        get
        {
            if (YardTuning.Current.spoilage == null) YardTuning.Current.spoilage = new YardTuning.SpoilageGroup();
            return YardTuning.Current.spoilage;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= Enter;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += Enter;
        Enter(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), UnityEngine.SceneManagement.LoadSceneMode.Single);
    }

    static void Enter(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (YardSave.InMenu()) return;
        if (scene.name != YardSave.YardScene) return;
        if (FindObjectOfType<YardSpoilage>() != null) return;
        new GameObject("YardSpoilage").AddComponent<YardSpoilage>();
    }

    // Fractions of a game minute are kept here so many small time steps add up correctly.
    float pendingMinutes;

    void OnEnable() { YardTime.OnForwardMinutes += Age; }
    void OnDisable() { YardTime.OnForwardMinutes -= Age; }

    public static bool Perishable(string id)
    {
        if (string.IsNullOrEmpty(id) || T.perishableIds == null) return false;
        foreach (string p in T.perishableIds) if (p == id) return true;
        return false;
    }

    public static float SpoilMinutes(string id)
    {
        float days = id == "rawmeat" ? T.rawMeatDays : id == "berries" ? T.berriesDays : T.cookedFoodDays;
        return Mathf.Max(1f, days) * 1440f;
    }

    // durability holds age in game minutes; -1 or 0 means fresh.
    public static bool IsSpoiled(string id, int durability)
    {
        return T.enabled && Perishable(id) && durability > 0 && durability >= SpoilMinutes(id);
    }

    public static string Label(string id, int durability)
    {
        if (!T.enabled || !Perishable(id)) return "";
        if (IsSpoiled(id, durability)) return " (spoiled)";
        if (durability > 0 && durability >= SpoilMinutes(id) * 0.6f) return " (stale)";
        return "";
    }

    static int AddAge(string id, int durability, float minutes)
    {
        if (!Perishable(id) || minutes < 1f) return durability;
        int age = durability <= 0 ? 0 : durability;
        return age + Mathf.FloorToInt(minutes);
    }

    void Age(float minutes)
    {
        if (!T.enabled || minutes <= 0f) return;
        pendingMinutes += minutes;
        if (pendingMinutes < 1f) return;
        minutes = Mathf.Floor(pendingMinutes);
        pendingMinutes -= minutes;
        YardPack pack = FindObjectOfType<YardPack>();
        if (pack != null) pack.AgeFood(minutes);
        foreach (YardChest chest in FindObjectsOfType<YardChest>())
        {
            if (chest == null || chest.Grid == null) continue;
            foreach (YardGridItem it in chest.Grid.Items)
                if (it != null) it.durability = AddAge(it.id, it.durability, minutes);
        }
    }

    public static int AgeOf(string id, int durability, float minutes) { return AddAge(id, durability, minutes); }

    // Called when the player eats food. Returns true if it was spoiled.
    public static bool OnEat(string id, int durability)
    {
        if (!IsSpoiled(id, durability)) return false;
        if (Random.Range(0f, 1f) > Mathf.Clamp01(T.illnessChance)) return false;
        YardClean clean = FindObjectOfType<YardClean>();
        if (clean != null) clean.ContractIllness();
        YardHud.ShowMessage("That food was spoiled.");
        return true;
    }
}

public partial class YardPack
{
    public void AgeFood(float minutes)
    {
        if (packGrid != null)
            foreach (YardGridItem it in packGrid.Items)
                if (it != null) it.durability = YardSpoilage.AgeOf(it.id, it.durability, minutes);
        if (hot != null)
            foreach (Stack s in hot)
                if (s != null) s.durability = YardSpoilage.AgeOf(s.id, s.durability, minutes);
        if (hand != null) hand.durability = YardSpoilage.AgeOf(hand.id, hand.durability, minutes);
    }
}
