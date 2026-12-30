using UnityEngine;

public class YardBush : MonoBehaviour
{
    int left = 3;
    float flash;
    SpriteRenderer body;

    void Awake()
    {
        body = GetComponent<SpriteRenderer>();
    }

    public void Hit()
    {
        if (left <= 0) return;
        left--;
        flash = 0.12f;
        if (left > 0) return;
        DropTwigs();
        Destroy(gameObject);
    }

    void DropTwigs()
    {
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        Vector2 origin = (Vector2)transform.position + Vector2.up * (tile * 0.2f);
        for (int i = 0; i < 3; i++)
        {
            float ang = 120f * i + Random.Range(-28f, 28f);
            float rad = ang * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            YardTwig.Spawn(origin, dir);
        }
    }

    void LateUpdate()
    {
        if (body != null && body.sprite != null)
            body.sortingOrder = YardFit.FootOrder(body.bounds.min.y);
    }

    void Update()
    {
        if (body == null) return;
        if (flash > 0f)
        {
            flash -= Time.deltaTime;
            body.color = new Color(0.78f, 1f, 0.7f, body.color.a);
        }
        else body.color = new Color(1f, 1f, 1f, body.color.a);
    }
}
