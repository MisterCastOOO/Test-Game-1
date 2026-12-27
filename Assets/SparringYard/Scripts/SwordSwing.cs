using UnityEngine;

public class SwordSwing : MonoBehaviour
{
    public Sprite[] slashFrames;
    public float range = 1.2f;
    public int damage = 20;

    TopDownWalker walker;
    SpriteRenderer slash;
    float swingT;
    float cooldown;
    bool hitThis;

    public bool Swinging => swingT > 0f;
    public float Swing01 => Mathf.Clamp01(swingT / 0.4f);

    void Awake()
    {
        walker = GetComponent<TopDownWalker>();
        var go = new GameObject("Slash");
        go.transform.SetParent(transform, false);
        slash = go.AddComponent<SpriteRenderer>();
        slash.sortingOrder = 5;
        slash.enabled = false;
    }

    void Update()
    {
        cooldown = Mathf.Max(0f, cooldown - Time.deltaTime);
        bool attack = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.J) || Input.GetMouseButtonDown(0);
        if (attack && cooldown <= 0f && swingT <= 0f)
        {
            swingT = 0.001f;
            cooldown = 0.46f;
            hitThis = false;
        }

        if (swingT <= 0f) return;

        swingT += Time.deltaTime;
        Vector2 aim = walker.AimDirection();

        if (!hitThis && swingT > 0.08f && swingT < 0.24f)
        {
            Vector2 origin = (Vector2)transform.position + aim * 0.55f;
            Collider2D[] hits = Physics2D.OverlapCircleAll(origin, range * 0.45f);
            foreach (var hit in hits)
            {
                var dummy = hit.GetComponent<PracticeDummy>();
                if (dummy == null) continue;
                dummy.Hit(damage);
                hitThis = true;
                break;
            }
        }

        if (swingT >= 0.4f) swingT = 0f;
    }
}
