using System.Collections.Generic;
using UnityEngine;

// Quick-store: press the quick-store key to move pack items into nearby chests
// that already hold the same kind of item.
public class YardQuickStore : MonoBehaviour
{
    public static YardTuning.QuickStoreGroup T
    {
        get
        {
            if (YardTuning.Current.quickStore == null) YardTuning.Current.quickStore = new YardTuning.QuickStoreGroup();
            return YardTuning.Current.quickStore;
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
        if (FindObjectOfType<YardQuickStore>() != null) return;
        new GameObject("YardQuickStore").AddComponent<YardQuickStore>();
    }

    void Update()
    {
        if (!T.enabled || !Input.GetKeyDown(T.key)) return;
        if (YardWorldMap.BlocksInput || YardSkills.BlocksInput || YardPauseMenu.IsOpen) return;
        Store();
    }

    void Store()
    {
        YardPack pack = FindObjectOfType<YardPack>();
        TopDownWalker player = FindObjectOfType<TopDownWalker>();
        if (pack == null || player == null || pack.Grid == null) return;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        float range = tile * Mathf.Max(0.5f, T.rangeTiles);
        var chests = new List<YardChest>();
        foreach (YardChest chest in FindObjectsOfType<YardChest>())
        {
            if (chest == null || chest.Grid == null) continue;
            if (Vector2.Distance(chest.transform.position, player.Feet()) <= range) chests.Add(chest);
        }
        if (chests.Count == 0)
        {
            YardHud.ShowMessage("No chest nearby.");
            return;
        }

        int moved = 0;
        var items = new List<YardGridItem>(pack.Grid.Items);
        foreach (YardGridItem item in items)
        {
            if (item == null || item.count <= 0) continue;
            foreach (YardChest chest in chests)
            {
                if (!Holds(chest, item.id)) continue;
                int before = item.count;
                int left = before;
                while (left > 0 && chest.Grid.TryAutoPlace(item.id, 1, item.fill, item.durability, pack.Stacks(item.id), YardPack.StackLimit))
                    left--;
                int stored = before - left;
                if (stored <= 0) continue;
                item.count -= stored;
                moved += stored;
                if (item.count <= 0)
                {
                    pack.Grid.Remove(item);
                    break;
                }
            }
        }
        if (moved > 0)
        {
            pack.Refresh();
            YardHud.ShowMessage("Stored " + moved + " item" + (moved == 1 ? "" : "s") + " in nearby chests.");
        }
        else YardHud.ShowMessage("Nothing to store in the nearby chests.");
    }

    static bool Holds(YardChest chest, string id)
    {
        foreach (YardGridItem it in chest.Grid.Items)
            if (it != null && it.id == id && it.count > 0) return true;
        return false;
    }
}
