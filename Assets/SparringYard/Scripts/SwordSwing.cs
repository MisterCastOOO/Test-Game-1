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
    float tile = 1f;

    void Awake()
    {
        walker = GetComponent<TopDownWalker>();
        var go = new GameObject("Slash");
        go.transform.SetParent(transform, false);
        slash = go.AddComponent<SpriteRenderer>();
        slash.sortingOrder = 5;
        slash.enabled = false;
    }

    void Start()
    {
        tile = YardFit.TileWorld();
        range = tile * 1.5f;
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

        if (swingT <= 0f)
        {
            slash.enabled = false;
            return;
        }

        swingT += Time.deltaTime;
        Vector2 aim = walker.AimDirection();
        float ang = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        slash.enabled = true;
        slash.transform.localPosition = (Vector3)(aim * 0.35f) + Vector3.up * 0.12f;
        slash.transform.rotation = Quaternion.Euler(0f, 0f, ang);
        if (slashFrames != null && slashFrames.Length > 0)
        {
            int i = Mathf.Clamp(Mathf.FloorToInt(swingT / 0.4f * slashFrames.Length), 0, slashFrames.Length - 1);
            slash.sprite = slashFrames[i];
        }

        if (!hitThis && swingT > 0.08f && swingT < 0.24f)
        {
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

        if (swingT >= 0.4f)
        {
            swingT = 0f;
            slash.enabled = false;
        }
    }
}
