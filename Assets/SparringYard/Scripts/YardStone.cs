using UnityEngine;

[DefaultExecutionOrder(120)]
public class YardStone : MonoBehaviour
{
    void OnEnable()
    {
        YardSolids.Add(YardSolids.Stones, this);
    }

    void OnDisable()
    {
        YardSolids.Remove(YardSolids.Stones, this);
    }

    SpriteRenderer body;
    TextMesh prompt;
    MeshRenderer promptRend;
    TopDownWalker player;
    public string itemId = "stone";
    public int amount = 1;
    bool taken;

    void Awake()
    {
        body = GetComponent<SpriteRenderer>();
        var label = new GameObject("Prompt");
        label.transform.SetParent(transform, false);
        label.transform.localPosition = new Vector3(0f, 0.7f, 0f);
        prompt = label.AddComponent<TextMesh>();
        prompt.text = "E";
        prompt.anchor = TextAnchor.MiddleCenter;
        prompt.alignment = TextAlignment.Center;
        prompt.characterSize = 0.16f;
        prompt.fontSize = 32;
        prompt.color = new Color(0.96f, 0.94f, 0.88f, 1f);
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font != null) prompt.font = font;
        prompt.GetComponent<MeshRenderer>().sortingOrder = 8000;
        promptRend = prompt.GetComponent<MeshRenderer>();
        label.SetActive(false);
    }

    void LateUpdate()
    {
        if (body != null && body.sprite != null)
            body.sortingOrder = YardFit.FootOrder(body.bounds.min.y);
        if (promptRend == null || player == null) return;
        bool south = player.Feet().y < transform.position.y;
        if (!south)
        {
            promptRend.sortingOrder = 8000;
            return;
        }
        SpriteRenderer playerBody = player.GetComponentInChildren<SpriteRenderer>();
        int playerOrder = playerBody != null ? playerBody.sortingOrder : YardFit.FootOrder(player.Feet().y);
        promptRend.sortingOrder = playerOrder - 2;
    }

    void Update()
    {
        if (taken) return;
        if (player == null) player = Object.FindObjectOfType<TopDownWalker>();
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        bool near = player != null && Vector2.Distance(transform.position, player.transform.position) <= tile * 1.15f;
        bool show = near && this == Nearest(tile) && !ChestClaims(tile);
        if (prompt != null)
        {
            if (YardPack.IsCoin(itemId)) prompt.text = "E  " + CoinPrompt(itemId);
            prompt.gameObject.SetActive(show);
        }
        if (!show || !Input.GetKeyDown(KeyCode.E) || YardCamp.ClaimedE) return;

        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null) return;
        bool added = pack.Give(itemId, amount);
        if (!added) return;
        taken = true;
        Destroy(gameObject);
    }

    static string CoinPrompt(string itemId)
    {
        if (itemId == YardPack.SilverId) return "Silver coins";
        if (itemId == YardPack.GoldId) return "Gold coins";
        return "Copper coins";
    }

    YardStone Nearest(float tile)
    {
        YardStone best = null;
        float bestD = tile * 1.15f;
        foreach (YardStone stone in YardSolids.Stones)
        {
            if (stone == null) continue;
            if (stone.taken || player == null) continue;
            float d = Vector2.Distance(stone.transform.position, player.transform.position);
            if (d <= bestD)
            {
                bestD = d;
                best = stone;
            }
        }
        return best;
    }

    bool ChestClaims(float tile)
    {
        if (player == null) return false;
        YardChest chest = Object.FindObjectOfType<YardChest>();
        if (chest == null) return false;
        if (chest.IsOpen) return true;
        return Vector2.Distance(chest.transform.position, player.transform.position) <= tile * 1.25f;
    }
}
