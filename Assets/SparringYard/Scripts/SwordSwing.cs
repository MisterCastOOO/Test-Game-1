using UnityEngine;

public class SwordSwing : MonoBehaviour
{
    public float range = 1.2f;
    public int damage = 20;

    // The punch lasts 0.48s. Damage lands when the fist is extended, not on the click.
    const float ContactTime = 0.28f;

    TopDownWalker walker;
    bool hitThis;
    float swingStart = -1f;
    float tile = 1f;

    void Awake()
    {
        walker = GetComponent<TopDownWalker>();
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
    }

    void ChopTree(Vector2 aim)
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null || pack.SelectedItemId() != "axe") return;
        YardTree best = null;
        float bestD = tile * 1.8f;
        Vector2 from = transform.position;
        foreach (YardTree tree in Object.FindObjectsOfType<YardTree>())
        {
            Vector2 to = (Vector2)tree.transform.position - from;
            float d = to.magnitude;
            if (d > bestD) continue;
            if (d > 0.05f && Vector2.Dot(to.normalized, aim) < 0.2f) continue;
            bestD = d;
            best = tree;
        }
        if (best != null) best.Chop();
    }
}