using UnityEngine;

// Phase 3 cozy art wiring: NPCs (villager/guard/bandit), town pieces, world extras, and Phase 3 item icons.
public static partial class YardCozyArt
{
    public static Sprite Phase3Icon(string id)
    {
        if (!Enabled || string.IsNullOrEmpty(id)) return null;
        switch (id)
        {
            case "snare": return Load("Items/snare_icon");
            case "caltrops": return Load("Items/caltrops_icon");
            case "dryingRack": return Load("WorldExtra/drying_rack");
            case "fishingRod":
            case "fishing_rod": return Load("Items/fishing_rod_icon");
            case "fishCarp":
            case "fish_carp":
            case "carp": return Load("Items/fish_carp_icon");
            case "fishPerch":
            case "fish_perch":
            case "perch": return Load("Items/fish_perch_icon");
            case "fishPike":
            case "fish_pike":
            case "pike": return Load("Items/fish_pike_icon");
            case "fishTrout":
            case "fish_trout":
            case "trout": return Load("Items/fish_trout_icon");
            case "chamomile":
            case "herb_chamomile": return Load("Items/herb_chamomile_icon");
            case "comfrey":
            case "herb_comfrey": return Load("Items/herb_comfrey_icon");
            case "yarrow":
            case "herb_yarrow": return Load("Items/herb_yarrow_icon");
            case "poultice": return Load("Items/poultice_icon");
            case "remedy": return Load("Items/remedy_icon");
            default: return null;
        }
    }

    public static Sprite TownPieceSprite(string kind, Vector2 centerTiles, Vector2 sizeTiles)
    {
        if (!Enabled || string.IsNullOrEmpty(kind)) return null;
        switch (kind)
        {
            case "house":
            {
                int h = Mathf.Abs(Mathf.RoundToInt(centerTiles.x * 73f + centerTiles.y * 19f)) % 2;
                return Load(h == 0 ? "Town/house_a" : "Town/house_b");
            }
            case "inn":
            case "tavern": return Load("Town/tavern");
            case "blacksmith":
            case "forge": return Load("Town/forge");
            case "well": return Load("Town/well");
            case "notice_board": return Load("Town/notice_board");
            case "market_stall":
            case "stall": return Load("Town/market_stall");
            case "fence":
                if (sizeTiles.x <= 0.6f && sizeTiles.y <= 0.6f) return Load("Town/fence_post");
                return sizeTiles.y > sizeTiles.x ? Load("Town/fence_v") : Load("Town/fence_h");
            case "fence_post": return Load("Town/fence_post");
            case "fence_gate_closed": return Load("Town/fence_gate_closed");
            case "fence_gate_open": return Load("Town/fence_gate_open");
            default: return null;
        }
    }

    public static Sprite ExtraSprite(string kind)
    {
        if (!Enabled || string.IsNullOrEmpty(kind)) return null;
        switch (kind)
        {
            case "dryingRack": return Load("WorldExtra/drying_rack");
            case "snare": return Load("WorldExtra/snare");
            case "caltrops": return Load("WorldExtra/caltrops");
            case "ruins_pillar": return Load("WorldExtra/ruins_pillar");
            case "ruins_wall": return Load("WorldExtra/ruins_wall");
            case "shipwreck_hull": return Load("WorldExtra/shipwreck_hull");
            case "jail_cell": return Load("WorldExtra/jail_cell");
            default: return null;
        }
    }

    public static void AttachRoutineNpc(GameObject host, YardRoutine routine, string role)
    {
        if (host == null || routine == null) return;
        var comp = host.GetComponent<YardCozyNpc>();
        if (comp == null) comp = host.AddComponent<YardCozyNpc>();
        comp.SetupRoutine(routine, role);
    }

    public static void AttachActorNpc(GameObject host, YardActor actor, string role)
    {
        if (host == null || actor == null) return;
        var comp = host.GetComponent<YardCozyNpc>();
        if (comp == null) comp = host.AddComponent<YardCozyNpc>();
        comp.SetupActor(actor, role);
    }
}

public class YardCozyNpc : MonoBehaviour
{
    YardRoutine routine;
    YardActor actor;
    string role = "villager";
    SpriteRenderer oldBody;
    SpriteRenderer overlay;
    Transform overlayTf;
    float animTime;

    public void SetupRoutine(YardRoutine r, string npcRole)
    {
        routine = r;
        actor = null;
        role = string.IsNullOrEmpty(npcRole) ? "villager" : npcRole;
    }

    public void SetupActor(YardActor a, string npcRole)
    {
        actor = a;
        routine = null;
        role = string.IsNullOrEmpty(npcRole) ? "guard" : npcRole;
    }

    void LateUpdate()
    {
        if (oldBody == null) oldBody = GetComponent<SpriteRenderer>();
        if (oldBody == null) return;

        bool hidden = (routine != null && routine.IsHiddenAtHome) || (actor != null && !actor.Alive);
        if (!YardCozyArt.Enabled || hidden)
        {
            if (overlay != null) overlay.enabled = false;
            if (!hidden) oldBody.enabled = true;
            return;
        }

        if (overlay == null)
        {
            var go = new GameObject("CozyNpc");
            go.transform.SetParent(transform, false);
            overlayTf = go.transform;
            overlay = go.AddComponent<SpriteRenderer>();
        }

        Vector2 dir = routine != null ? routine.FacingDir : (actor != null ? actor.FacingDir : Vector2.down);
        bool moving = routine != null ? routine.IsMoving : (actor != null && actor.IsMoving);
        bool hitFlash = actor != null && actor.IsHitFlashing;

        bool flipX;
        string d = YardCozyArt.FourDir(dir, out flipX);
        animTime += Time.deltaTime;
        string frame;
        if (moving)
        {
            int idx = (Mathf.FloorToInt(animTime * 8f) % 4) + 1;
            frame = "walk_0" + idx;
        }
        else
        {
            int idx = (Mathf.FloorToInt(animTime * 2f) % 2) + 1;
            frame = "idle_0" + idx;
        }

        Sprite s = YardCozyArt.Load("NPC/" + role + "_" + d + "_" + frame);
        if (s == null)
        {
            overlay.enabled = false;
            oldBody.enabled = true;
            return;
        }

        oldBody.enabled = false;
        overlay.enabled = true;
        overlay.sprite = s;
        overlay.flipX = flipX;
        overlay.color = hitFlash ? Color.white : Color.white;
        if (hitFlash) overlay.color = new Color(1f, 0.45f, 0.45f, 1f);
        overlay.sortingLayerID = oldBody.sortingLayerID;
        overlay.sortingOrder = oldBody.sortingOrder;
        Vector3 ps = transform.lossyScale;
        float sx = Mathf.Abs(ps.x) > 0.0001f ? 1f / ps.x : 1f;
        float sy = Mathf.Abs(ps.y) > 0.0001f ? 1f / ps.y : 1f;
        overlayTf.localScale = new Vector3(sx, sy, 1f);
        overlayTf.localPosition = new Vector3(0f, -0.5f, 0f);
    }
}
