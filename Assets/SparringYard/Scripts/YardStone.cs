using UnityEngine;

public class YardStone : MonoBehaviour
{
    SpriteRenderer body;
    TextMesh prompt;
    TopDownWalker player;
    bool taken;

    void Awake()
    {
        body = GetComponent<SpriteRenderer>();
        var label = new GameObject("Prompt");
        label.transform.SetParent(transform, false);
        label.transform.localPosition = new Vector3(0f, 1.15f, 0f);
        prompt = label.AddComponent<TextMesh>();
        prompt.text = "E";
        prompt.anchor = TextAnchor.MiddleCenter;
        prompt.alignment = TextAlignment.Center;
        prompt.characterSize = 0.35f;
        prompt.fontSize = 32;
        prompt.color = new Color(0.96f, 0.94f, 0.88f, 1f);
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font != null) prompt.font = font;
        prompt.GetComponent<MeshRenderer>().sortingOrder = 8000;
        label.SetActive(false);
    }

    void LateUpdate()
    {
        if (body != null && body.sprite != null)
            body.sortingOrder = YardFit.FootOrder(body.bounds.min.y);
    }

    void Update()
    {
        if (taken) return;
        if (player == null) player = Object.FindObjectOfType<TopDownWalker>();
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        bool near = player != null && Vector2.Distance(transform.position, player.transform.position) <= tile * 1.15f;
        bool show = near && this == Nearest(tile) && !ChestClaims(tile);
        if (prompt != null) prompt.gameObject.SetActive(show);
        if (!show || !Input.GetKeyDown(KeyCode.E)) return;

        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null || !pack.Give("stone", 1)) return;
        taken = true;
        Destroy(gameObject);
    }

    YardStone Nearest(float tile)
    {
        YardStone best = null;
        float bestD = tile * 1.15f;
        foreach (YardStone stone in Object.FindObjectsOfType<YardStone>())
        {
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
