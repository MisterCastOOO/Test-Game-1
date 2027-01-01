using UnityEngine;

public class YardBush : MonoBehaviour
{
    void OnEnable()
    {
        YardSolids.Add(YardSolids.Bushes, this);
    }

    void OnDisable()
    {
        YardSolids.Remove(YardSolids.Bushes, this);
    }

    int left;
    float flash;
    float die;
    bool dying;
    SpriteRenderer body;
    public bool IsBroken { get { return dying || left <= 0; } }
    YardShake shake;

    void Awake()
    {
        left = YardTuning.Current.gathering.bushHits;
        body = GetComponent<SpriteRenderer>();
        shake = gameObject.AddComponent<YardShake>();
    }

    public void Hit()
    {
        if (dying || left <= 0) return;
        left--;
        flash = 0.12f;
        if (shake != null) shake.Kick();
        if (left > 0) return;
        dying = true;
        die = 0.14f;
    }

    void DropTwigs()
    {
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        Vector2 origin = (Vector2)transform.position + Vector2.up * (tile * 0.2f);
        for (int i = 0; i < YardTuning.Current.gathering.bushTwigs; i++)
        {
            float ang = 120f * i + Random.Range(-28f, 28f);
            float rad = ang * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            YardTwig.Spawn(origin, dir);
        }
        for (int i = 0; i < YardTuning.Current.gathering.bushThatch; i++)
        {
            float ang = 90f + 80f * i + Random.Range(-20f, 20f);
            float rad = ang * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            YardTwig.Spawn(origin, dir, "thatch", "Items/Thatch", 0.45f);
        }
        YardTuning.FarmingGroup farm = YardTuning.Current.farming != null ? YardTuning.Current.farming : new YardTuning.FarmingGroup();
        if (Random.Range(0f, 1f) < farm.wildSeedDropChance)
        {
            string seedId = Random.Range(0f, 1f) < farm.wheatSeedShare ? "turnipSeed" : "wheatSeed";
            float ang = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            YardTwig.Spawn(origin, new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)), seedId, "Items/Thatch", farm.seedDropLengthTiles);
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
            body.color = new Color(0.78f, 1f, 0.7f, body.color.a);
            if (die <= 0f)
            {
                DropTwigs();
                Destroy(gameObject);
            }
            return;
        }
        if (flash > 0f)
        {
            flash -= Time.deltaTime;
            body.color = new Color(0.78f, 1f, 0.7f, body.color.a);
        }
        else body.color = new Color(1f, 1f, 1f, body.color.a);
    }
}
