using UnityEngine;

public class SwordSwing : MonoBehaviour
{
    public float range = 1.2f;
    public int damage = 20;

    // The punch lasts 0.48s. Damage lands when the fist is extended, not on the click.
    // Read from the tuning table (combat.hitContactSeconds).
    // Hit time now comes from the weapon snapshotted at the start of the swing (YardWeaponStats.hitContactSeconds).

    TopDownWalker walker;
    bool hitThis;
    float swingStart = -1f;
    float tile = 1f;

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

    void Update()
    {
        if (walker == null) return;

        if (!walker.Attacking)
        {
            swingStart = -1f;
            hitThis = false;
            return;
        }

        // The weapon was snapshotted when the swing started, so switching hotbar
        // slots mid-swing cannot mix stats.
        YardWeaponStats stats = walker.SwingStats;
        if (swingStart < 0f) swingStart = Time.time;
        if (hitThis || Time.time - swingStart < stats.hitContactSeconds) return;

        hitThis = true;
        Vector2 aim = walker.AimDirection();
        int hitDamage = YardWeaponSkills.DamageWithSkill(stats);
        bool livingHit = Strike(aim, stats, hitDamage);
        // Weapon XP only for a hit on a living enemy or animal, once per swing.
        // The practice dummy, misses, punches and the pickaxe give no weapon XP.
        if (livingHit && stats.IsWeaponSkill) YardWeaponSkills.AwardHit(stats.type);
        ChopTree(aim);
        HitBush(aim);
        HitBoulder(aim);
    }

    // Returns true if a living enemy or animal was hit.
    bool Strike(Vector2 aim, YardWeaponStats stats, int hitDamage)
    {
        bool living = false;
        Vector2 from = (Vector2)transform.position;
        Collider2D[] hits;
        if (stats.thrust)
            hits = Physics2D.OverlapCircleAll(from, tile * (stats.spearReachTiles + 1f));
        else
            hits = Physics2D.OverlapCircleAll(from + aim * (tile * stats.hitAheadTiles), tile * stats.hitRadiusTiles);
        var seenDummy = new System.Collections.Generic.List<PracticeDummy>();
        var seenBone = new System.Collections.Generic.List<SkeletonEnemy>();
        foreach (var hit in hits)
        {
            if (hit == null) continue;
            if (stats.thrust && !InThrust(hit, from, aim, stats)) continue;
            var dummy = hit.GetComponent<PracticeDummy>();
            if (dummy != null && !seenDummy.Contains(dummy))
            {
                seenDummy.Add(dummy);
                dummy.Hit(hitDamage);
            }
            var bone = hit.GetComponent<SkeletonEnemy>();
            if (bone != null && !seenBone.Contains(bone))
            {
                seenBone.Add(bone);
                if (bone.Alive) living = true;
                bone.Hit(hitDamage);
            }
        }
        return living;
    }

    // Narrow thrust: from the player out to spearReachTiles ahead, spearHalfWidthTiles to each side.
    // The target counts if its body circle comes within the thrust's half-width of that line.
    bool InThrust(Collider2D col, Vector2 from, Vector2 aim, YardWeaponStats stats)
    {
        float reach = tile * stats.spearReachTiles;
        float half = tile * stats.spearHalfWidthTiles;
        Vector2 side = new Vector2(-aim.y, aim.x);
        Vector2 c = col.transform.position;
        SpriteRenderer sr = col.GetComponent<SpriteRenderer>();
        if (sr != null && sr.sprite != null) c = new Vector2(sr.bounds.center.x, sr.bounds.min.y + tile * 0.3f);
        float body = tile * 0.35f;
        CircleCollider2D circle = col as CircleCollider2D;
        if (circle != null) body = circle.radius * Mathf.Abs(col.transform.lossyScale.x);
        float along = Vector2.Dot(c - from, aim);
        float off = Mathf.Abs(Vector2.Dot(c - from, side));
        if (along < -body || along > reach + body) return false;
        // Past the tip or behind the player, measure to that end of the thrust.
        float over = along < 0f ? -along : along > reach ? along - reach : 0f;
        float gapSide = Mathf.Max(0f, off - half);
        return over * over + gapSide * gapSide <= body * body;
    }

    // True when the selected axe is aimed at a tree it can chop, using the same
    // search as ChopTree. Such a swing keeps the baseline gathering timing.
    public bool AxeTreeAhead()
    {
        if (walker == null) return false;
        if (tile <= 0f) tile = YardFit.TileWorld();
        return FindTree(walker.AimDirection()) != null;
    }

    void ChopTree(Vector2 aim)
    {
        YardTree best = FindTree(aim);
        if (best != null) best.Chop();
    }

    YardTree FindTree(Vector2 aim)
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        // Empty hands punch. Only the axe, selected on the hotbar, cuts a tree.
        if (pack == null || !YardWeapons.IsAxe(pack.SelectedItemId())) return null;
        YardTree best = null;
        float bestD = tile * 1.35f;
        Vector2 from = walker != null ? walker.Feet() : (Vector2)transform.position;
        foreach (YardTree tree in Object.FindObjectsOfType<YardTree>())
        {
            SpriteRenderer sr = tree.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) continue;
            if (tree.Down)
            {
                Bounds box = tree.FallenBody();
                Vector2 point = new Vector2(
                    Mathf.Clamp(from.x, box.min.x, box.max.x),
                    Mathf.Clamp(from.y, box.min.y, box.max.y));
                float gap = Vector2.Distance(from, point);
                if (gap > tile * 1.2f) continue;
                if (gap > 0.05f && Vector2.Dot((point - from).normalized, aim) < 0.05f) continue;
                if (gap < bestD)
                {
                    bestD = gap;
                    best = tree;
                }
                continue;
            }
            // The pivot sits on the ground. Aim from the feet so the south side connects.
            Vector2 trunk = new Vector2(sr.bounds.center.x, sr.bounds.min.y + tile * 0.2f);
            Vector2 to = trunk - from;
            float d = to.magnitude;
            if (d > bestD || d < 0.01f) continue;
            if (Vector2.Dot(to.normalized, aim) < 0.05f) continue;
            bestD = d;
            best = tree;
        }
        return best;
    }

    void HitBush(Vector2 aim)
    {
        YardBush best = null;
        float bestD = tile * 1.35f;
        Vector2 from = walker != null ? walker.Feet() : (Vector2)transform.position;
        foreach (YardBush bush in Object.FindObjectsOfType<YardBush>())
        {
            SpriteRenderer sr = bush.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) continue;
            Vector2 at = sr.bounds.center;
            Vector2 to = at - from;
            float d = to.magnitude;
            if (d > bestD || d < 0.01f) continue;
            if (Vector2.Dot(to.normalized, aim) < 0.05f) continue;
            bestD = d;
            best = bush;
        }
        if (best != null) best.Hit();
    }

    void HitBoulder(Vector2 aim)
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null || pack.SelectedItemId() != "pick") return;
        YardBoulder best = null;
        float bestD = tile * 1.35f;
        Vector2 from = walker != null ? walker.Feet() : (Vector2)transform.position;
        foreach (YardBoulder rock in Object.FindObjectsOfType<YardBoulder>())
        {
            SpriteRenderer sr = rock.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) continue;
            Vector2 at = sr.bounds.center;
            Vector2 to = at - from;
            float d = to.magnitude;
            if (d > bestD || d < 0.01f) continue;
            if (Vector2.Dot(to.normalized, aim) < 0.05f) continue;
            bestD = d;
            best = rock;
        }
        if (best != null) best.Hit();
    }
}