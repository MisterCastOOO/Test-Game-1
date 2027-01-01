using UnityEngine;

public class YardBoulder : MonoBehaviour
{
    void OnEnable()
    {
        YardSolids.Add(YardSolids.Boulders, this);
    }

    void OnDisable()
    {
        YardSolids.Remove(YardSolids.Boulders, this);
    }

    int left;
    float flash;
    float die;
    bool dying;
    SpriteRenderer body;
    public bool IsBroken { get { return dying || left <= 0; } }
    public int HitsLeft { get { return left; } }
    public bool Dying { get { return dying; } }
    YardShake shake;

    void Awake()
    {
        left = YardTuning.Current.gathering.boulderHits;
        body = GetComponent<SpriteRenderer>();
        shake = gameObject.AddComponent<YardShake>();
    }

    public bool Hit()
    {
        if (dying || left <= 0) return false;
        left--;
        YardSkills.Gain(YardSkill.Mining);
        YardHitFeedback.OnHit(transform.position, "rock");
        flash = 0.12f;
        if (shake != null) shake.Kick();
        if (left > 0) return true;
        dying = true;
        die = 0.14f;
        return true;
    }

    void DropStones()
    {
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        Vector2 origin = (Vector2)transform.position + Vector2.up * (tile * 0.25f);
        for (int i = 0; i < YardTuning.Current.gathering.boulderStones; i++)
        {
            float ang = 120f * i + Random.Range(-28f, 28f);
            float rad = ang * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            YardTwig.Spawn(origin, dir, "stone", "Items/Stone", 0.42f);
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
        if (dying)
        {
            die -= Time.deltaTime;
            body.color = new Color(0.85f, 0.88f, 0.92f, body.color.a);
            if (die <= 0f)
            {
                DropStones();
                Destroy(gameObject);
            }
            return;
        }
        if (flash > 0f)
        {
            flash -= Time.deltaTime;
            body.color = new Color(0.85f, 0.88f, 0.92f, body.color.a);
        }
        else body.color = new Color(1f, 1f, 1f, body.color.a);
    }
}
