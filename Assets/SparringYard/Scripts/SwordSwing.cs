using System.Collections.Generic;
using UnityEngine;

public class SwordSwing : MonoBehaviour
{
    public float range = 1.2f;
    public int damage = 20;

    // The punch lasts 0.48s. Damage lands when the fist is extended, not on the click.
    // Read from the tuning table (combat.hitContactSeconds).
    static float ContactTime { get { return YardTuning.Current.combat.hitContactSeconds; } }

    TopDownWalker walker;
    YardPack cachedPack;
    bool hitThis;
    float swingStart = -1f;
    float tile = 1f;
    readonly List<YardChunks.LoadedChunk> nearbyChunks = new List<YardChunks.LoadedChunk>(4);

    void Awake()
    {
        walker = GetComponent<TopDownWalker>();
        damage = YardTuning.Current.combat.swingDamage;
    }

    void Start()
    {
        tile = YardFit.TileWorld();
        range = tile * 1.5f;
    }

    public void Cancel()
    {
        swingStart = -1f;
        hitThis = false;
    }

    void Update()
    {
        if (walker == null) return;
        if (Application.isPlaying && walker.EnsureDefense() != null)
        {
            YardDefense defense = walker.Defense;
            defense.Refresh();
            if (defense.PreventsAttack) return;
        }

        if (!walker.Attacking)
        {
            swingStart = -1f;
            hitThis = false;
            return;
        }

        if (swingStart < 0f) swingStart = Time.time;
        if (hitThis || Time.time - swingStart < ContactTime / walker.AttackSpeed) return;

        hitThis = true;
        Vector2 aim = walker.AimDirection();
        Vector2 origin = (Vector2)transform.position + aim * (tile * 0.9f);
        Collider2D[] hits = Physics2D.OverlapCircleAll(origin, tile * 0.7f);
        float combat = YardSkills.Multiplier(YardSkill.Combat);
        int hitDamage = combat == 1f ? damage : Mathf.RoundToInt(damage * combat);
        bool combatHit = false;
        foreach (var hit in hits)
        {
            var dummy = hit.GetComponent<PracticeDummy>();
            if (dummy != null)
            {
                dummy.Hit(hitDamage);
                combatHit = true;
            }
            var bone = hit.GetComponent<SkeletonEnemy>();
            if (bone != null)
            {
                if (bone.Alive) combatHit = true;
                bone.Hit(hitDamage);
            }
        }
        // One award per swing that lands, even if several colliders are touched.
        if (combatHit) YardSkills.Gain(YardSkill.Combat);
        if (cachedPack == null) cachedPack = Object.FindObjectOfType<YardPack>();
        YardPack pack = cachedPack;
        string used = pack != null ? pack.SelectedItemId() : null;
        bool chopped = ChopTree(aim);
        HitBush(aim);
        bool mined = HitBoulder(aim);
        if (pack != null && (chopped || mined)) pack.WearSelectedTool(used);
    }

    // Classify the swing before it starts so its stamina cost is charged only once.
    public bool IsGatheringSwing()
    {
        Vector2 aim = walker != null ? walker.AimDirection() : Vector2.down;
        YardTree tree = FindTree(aim);
        if (tree != null) return true;
        return FindBoulder(aim) != null;
    }

    bool ChopTree(Vector2 aim)
    {
        YardTree best = FindTree(aim);
        return best != null && best.Chop();
    }

    YardTree FindTree(Vector2 aim)
    {
        if (cachedPack == null) cachedPack = Object.FindObjectOfType<YardPack>();
        // Empty hands punch. Only the axe, selected on the hotbar, cuts a tree.
        if (cachedPack == null) return null;
        string held = cachedPack.SelectedItemId();
        if (held != "axe" && held != "crudeAxe") return null;
        YardTree best = null;
        float bestD = tile * 1.35f;
        Vector2 from = walker != null ? walker.Feet() : (Vector2)transform.position;
        if (YardChunks.Current != null)
        {
            YardChunks.Current.FillNearbyChunks(from, tile * 3f, nearbyChunks);
            for (int c = 0; c < nearbyChunks.Count; c++)
            {
                List<YardTree> list = nearbyChunks[c].trees;
                for (int i = 0; i < list.Count; i++)
                    ConsiderTree(list[i], from, aim, ref best, ref bestD);
            }
        }
        else
        {
            foreach (YardTree tree in Object.FindObjectsOfType<YardTree>())
                ConsiderTree(tree, from, aim, ref best, ref bestD);
        }
        return best;
    }

    void ConsiderTree(YardTree tree, Vector2 from, Vector2 aim, ref YardTree best, ref float bestD)
    {
        if (tree == null) return;
        SpriteRenderer sr = tree.GetComponent<SpriteRenderer>();
        if (sr == null || sr.sprite == null) return;
        if (tree.Down)
        {
            Bounds box = tree.FallenBody();
            Vector2 point = new Vector2(
                Mathf.Clamp(from.x, box.min.x, box.max.x),
                Mathf.Clamp(from.y, box.min.y, box.max.y));
            float gap = Vector2.Distance(from, point);
            if (gap > tile * 1.2f) return;
            if (gap > 0.05f && Vector2.Dot((point - from).normalized, aim) < 0.05f) return;
            if (gap < bestD)
            {
                bestD = gap;
                best = tree;
            }
            return;
        }
        // The pivot sits on the ground. Aim from the feet so the south side connects.
        Vector2 trunk = new Vector2(sr.bounds.center.x, sr.bounds.min.y + tile * 0.2f);
        Vector2 to = trunk - from;
        float d = to.magnitude;
        if (d > bestD || d < 0.01f) return;
        if (Vector2.Dot(to.normalized, aim) < 0.05f) return;
        bestD = d;
        best = tree;
    }

    void HitBush(Vector2 aim)
    {
        YardBush best = null;
        float bestD = tile * 1.35f;
        Vector2 from = walker != null ? walker.Feet() : (Vector2)transform.position;
        if (YardChunks.Current != null)
        {
            YardChunks.Current.FillNearbyChunks(from, tile * 2.5f, nearbyChunks);
            for (int c = 0; c < nearbyChunks.Count; c++)
            {
                List<YardBush> list = nearbyChunks[c].bushes;
                for (int i = 0; i < list.Count; i++)
                    ConsiderBush(list[i], from, aim, ref best, ref bestD);
            }
        }
        else
        {
            foreach (YardBush bush in Object.FindObjectsOfType<YardBush>())
                ConsiderBush(bush, from, aim, ref best, ref bestD);
        }
        if (best != null) best.Hit();
    }

    void ConsiderBush(YardBush bush, Vector2 from, Vector2 aim, ref YardBush best, ref float bestD)
    {
        if (bush == null) return;
        SpriteRenderer sr = bush.GetComponent<SpriteRenderer>();
        if (sr == null || sr.sprite == null) return;
        Vector2 at = sr.bounds.center;
        Vector2 to = at - from;
        float d = to.magnitude;
        if (d > bestD || d < 0.01f) return;
        if (Vector2.Dot(to.normalized, aim) < 0.05f) return;
        bestD = d;
        best = bush;
    }

    bool HitBoulder(Vector2 aim)
    {
        YardBoulder best = FindBoulder(aim);
        return best != null && best.Hit();
    }

    YardBoulder FindBoulder(Vector2 aim)
    {
        if (cachedPack == null) cachedPack = Object.FindObjectOfType<YardPack>();
        if (cachedPack == null) return null;
        string held = cachedPack.SelectedItemId();
        if (held != "pick" && held != "crudePick") return null;
        YardBoulder best = null;
        float bestD = tile * 1.35f;
        Vector2 from = walker != null ? walker.Feet() : (Vector2)transform.position;
        if (YardChunks.Current != null)
        {
            YardChunks.Current.FillNearbyChunks(from, tile * 2.5f, nearbyChunks);
            for (int c = 0; c < nearbyChunks.Count; c++)
            {
                List<YardBoulder> list = nearbyChunks[c].boulders;
                for (int i = 0; i < list.Count; i++)
                    ConsiderBoulder(list[i], from, aim, ref best, ref bestD);
            }
        }
        else
        {
            foreach (YardBoulder rock in Object.FindObjectsOfType<YardBoulder>())
                ConsiderBoulder(rock, from, aim, ref best, ref bestD);
        }
        return best;
    }

    void ConsiderBoulder(YardBoulder rock, Vector2 from, Vector2 aim, ref YardBoulder best, ref float bestD)
    {
        if (rock == null) return;
        SpriteRenderer sr = rock.GetComponent<SpriteRenderer>();
        if (sr == null || sr.sprite == null) return;
        Vector2 at = sr.bounds.center;
        Vector2 to = at - from;
        float d = to.magnitude;
        if (d > bestD || d < 0.01f) return;
        if (Vector2.Dot(to.normalized, aim) < 0.05f) return;
        bestD = d;
        best = rock;
    }
}
