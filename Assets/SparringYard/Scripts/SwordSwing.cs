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
    }
}