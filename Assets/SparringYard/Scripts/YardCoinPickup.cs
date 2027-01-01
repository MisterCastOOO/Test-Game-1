using UnityEngine;
using UnityEngine.SceneManagement;

// Temporary test supply: copper, silver and gold coin piles near the starting spot.
// Pickup uses the same E interaction as stones.
public class YardCoinPickup : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != YardSave.YardScene) return;
        if (Object.FindObjectOfType<YardCoinPickup>() != null) return;
        new GameObject("YardCoinPickup").AddComponent<YardCoinPickup>();
    }

    void Start()
    {
        YardTuning.CoinsGroup tuning = YardTuning.Current.coins;
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        if (player == null) return;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        MakePile(player.transform.position, tuning.copperPileTiles, tile, YardPack.CopperId, tuning.testCopper);
        MakePile(player.transform.position, tuning.silverPileTiles, tile, YardPack.SilverId, tuning.testSilver);
        MakePile(player.transform.position, tuning.goldPileTiles, tile, YardPack.GoldId, tuning.testGold);
    }

    void MakePile(Vector3 origin, Vector2 offset, float tile, string id, int count)
    {
        if (count <= 0) return;
        var go = new GameObject("TestCoins_" + id);
        go.transform.position = origin + new Vector3(offset.x * tile, offset.y * tile, 0f);
        // 1x: the 48x48 coin art is drawn at its native 64 pixels per unit.
        go.transform.localScale = Vector3.one;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = YardPack.GroundCoinSprite(id, count);
        var pickup = go.AddComponent<YardStone>();
        pickup.itemId = id;
        pickup.amount = count;
    }
}
