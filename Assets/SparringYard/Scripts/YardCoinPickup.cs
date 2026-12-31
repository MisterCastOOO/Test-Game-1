using UnityEngine;
using UnityEngine.SceneManagement;

// Temporary test supply: two piles of coins near the starting spot.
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
        if (tuning.testCoinsPerPile <= 0 || player == null) return;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        MakePile(player.transform.position, tuning.firstTestPileTiles, tile, tuning.testCoinsPerPile);
        MakePile(player.transform.position, tuning.secondTestPileTiles, tile, tuning.testCoinsPerPile);
    }

    void MakePile(Vector3 origin, Vector2 offset, float tile, int count)
    {
        var go = new GameObject("TestCoins");
        go.transform.position = origin + new Vector3(offset.x * tile, offset.y * tile, 0f);
        go.transform.localScale = new Vector3(tile, tile, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Resources.Load<Sprite>("Items/Coin");
        var pickup = go.AddComponent<YardStone>();
        pickup.itemId = YardPack.CoinId;
        pickup.amount = count;
    }
}
