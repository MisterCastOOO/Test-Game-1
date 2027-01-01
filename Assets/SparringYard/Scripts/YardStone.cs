using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(120)]
public class YardStone : MonoBehaviour
{
    static readonly List<YardChunks.LoadedChunk> nearbyChunks = new List<YardChunks.LoadedChunk>(4);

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
    YardChest cachedChest;
    YardPack cachedPack;
    public string itemId = "stone";
    bool taken;
    public bool Taken { get { return taken; } }
    public bool IsTaken { get { return taken; } }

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
        if (prompt != null) prompt.gameObject.SetActive(show);
        if (!near || !Input.GetKeyDown(KeyCode.E) || YardInteract.EConsumedFor(YardInteract.EKind.Pickup, this) || YardSkills.BlocksInput || YardWorldMap.BlocksInput || YardDeath.InDeath || YardSleep.IsSleeping) return;

        if (cachedPack == null) cachedPack = Object.FindObjectOfType<YardPack>();
        int amount = itemId == "stick" ? Mathf.Max(1, YardTuning.Current.crafting.branchSticks) : 1;
        if (cachedPack == null || !cachedPack.Give(itemId, amount)) return;
        taken = true;
        YardInteract.ConsumeE();
        Destroy(gameObject);
    }

    YardStone Nearest(float tile)
    {
        if (player == null) return null;
        YardStone best = null;
        float bestD = tile * 1.15f;
        Vector3 p = player.transform.position;
        if (YardChunks.Current != null)
        {
            YardChunks.Current.FillNearbyChunks(p, tile * 2f, nearbyChunks);
            for (int c = 0; c < nearbyChunks.Count; c++)
            {
                List<YardStone> list = nearbyChunks[c].pickups;
                for (int i = 0; i < list.Count; i++)
                {
                    YardStone stone = list[i];
                    if (stone == null || stone.taken) continue;
                    float d = Vector2.Distance(stone.transform.position, p);
                    if (d <= bestD)
                    {
                        bestD = d;
                        best = stone;
                    }
                }
            }
            return best;
        }
        foreach (YardStone stone in YardSolids.Stones)
        {
            if (stone == null) continue;
            if (stone.taken) continue;
            float d = Vector2.Distance(stone.transform.position, p);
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
        cachedChest = YardChest.Relevant();
        if (cachedChest == null) return false;
        if (cachedChest.IsOpen) return true;
        return Vector2.Distance(cachedChest.transform.position, player.transform.position) <= tile * 1.25f;
    }
}
