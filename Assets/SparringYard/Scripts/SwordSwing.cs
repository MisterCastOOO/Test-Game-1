using UnityEngine;

public class SwordSwing : MonoBehaviour
{
    public Sprite[] slashFrames;
    public float range = 1.2f;
    public int damage = 20;

    TopDownWalker walker;
    float cooldown;
    bool hitThis;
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
        cooldown = Mathf.Max(0f, cooldown - Time.deltaTime);
        if (walker == null) return;

        if (walker.Attacking && cooldown <= 0f)
        {
            cooldown = 0.48f;
            hitThis = false;
        }

        if (!walker.Attacking || hitThis) return;
        if (!hitThis)
        {
            Vector2 aim = walker.AimDirection();
            Vector2 origin = (Vector2)transform.position + aim * (tile * 0.9f);
            Collider2D[] hits = Physics2D.OverlapCircleAll(origin, tile * 0.7f);
            foreach (var hit in hits)
            {
                var dummy = hit.GetComponent<PracticeDummy>();
                if (dummy == null) continue;
                dummy.Hit(damage);
                hitThis = true;
                break;
            }
        }
    }
}
