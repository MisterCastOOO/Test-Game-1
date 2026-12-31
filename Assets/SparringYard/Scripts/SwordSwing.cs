using UnityEngine;

public class SwordSwing : MonoBehaviour
{
    public float range = 1.2f;
    public int damage = 20;

    // The punch lasts 0.48s. Damage lands when the fist is extended, not on the click.
    // Read from the tuning table (combat.hitContactSeconds).
    static float ContactTime { get { return YardTuning.Current.combat.hitContactSeconds; } }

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
        if (hitThis || Time.time - swingStart < ContactTime) return;

        hitThis = true;
        Vector2 aim = walker.AimDirection();
        Vector2 origin = (Vector2)transform.position + aim * (tile * 0.9f);
        Collider2D[] hits = Physics2D.OverlapCircleAll(origin, tile * 0.7f);
        foreach (var hit in hits)
        {
            var dummy = hit.GetComponent<PracticeDummy>();
            if (dummy != null) dummy.Hit(damage);
            var bone = hit.GetComponent<SkeletonEnemy>();
            if (bone != null) bone.Hit(damage);
        }
        ChopTree(aim);
        HitBush(aim);
        HitBoulder(aim);
    }

    // Classify the swing before it starts so its stamina cost is charged only once.
    public bool IsGatheringSwing()
    {
        Vector2 aim = walker != null ? walker.AimDirection() : Vector2.down;
        YardTree tree = FindTree(aim);
        if (tree != null) return true;
        return FindBoulder(aim) != null;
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
        if (pack == null || pack.SelectedItemId() != "axe") return null;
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
        YardBoulder best = FindBoulder(aim);
        if (best != null) best.Hit();
    }

    YardBoulder FindBoulder(Vector2 aim)
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null || pack.SelectedItemId() != "pick") return null;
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
        return best;
    }
}