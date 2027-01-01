using System.Collections.Generic;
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

    // Berry picking. picks counts finished berry picks since the berries last grew back.
    // regrowAt is the clock time (game minutes) when they grow back, or -1 if no timer runs.
    int picks;
    float regrowAt = -1f;

    // Berry bushes (about 1 in 3). A berry bush gives berries when picked or broken.
    // After picking it looks bare and grows its berries back when its regrow timer ends.
    // Both kinds of bush give twigs and thatch only when broken.
    bool berry;
    Sprite berrySprite;
    Sprite bareSprite;

    // How close the player must stand to pick, in tiles (feet to the bush's base).
    public const float ReachTiles = 1.8f;

    void Awake()
    {
        left = YardTuning.Current.gathering.bushHits;
        body = GetComponent<SpriteRenderer>();
        shake = gameObject.AddComponent<YardShake>();
        // Native size at 64 pixels per unit. The bottom-center pivot keeps the base planted.
        transform.localScale = Vector3.one;
    }

    public bool Dying { get { return dying; } }

    // Only a berry bush that still has berries can be picked.
    public bool CanPick
    {
        get
        {
            return !dying && berry && picks < Mathf.Max(1, YardTuning.Current.berries.berryPicksPerGrowth);
        }
    }

    public bool IsBerry { get { return berry; } }

    // Called by YardScatter when the bush is placed.
    public void MakeBerry()
    {
        berry = true;
        berrySprite = Resources.Load<Sprite>("World/BerryBush");
        bareSprite = Resources.Load<Sprite>("World/BerryBushBare");
        if (body != null && berrySprite != null) body.sprite = berrySprite;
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
        regrowAt = -1f;
        YardPick.CancelIf(this);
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
        if (berry && picks == 0) DropBerries();
    }

    // Right-click menu. Only offers Pick while the berry bush can still be picked.
    public void OpenMenu()
    {
        if (!CanPick)
        {
            YardAct.Hide();
            return;
        }
        var choices = new List<YardAct.Choice>();
        choices.Add(new YardAct.Choice { label = "Pick", act = BeginPick });
        YardAct.Show(Input.mousePosition, choices);
    }

    void BeginPick()
    {
        if (!CanPick) return;
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        if (player == null || !player.Alive) return;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        if (Vector2.Distance(player.Feet(), Base()) > tile * ReachTiles) return;
        YardPick.Begin(this, player);
    }

    public Vector2 Base()
    {
        if (body != null && body.sprite != null)
            return new Vector2(body.bounds.center.x, body.bounds.min.y);
        return transform.position;
    }

    // The pick finished. Give the berries and leave the bush bare until they regrow.
    public void FinishPick()
    {
        if (!CanPick) return;
        DropBerries();
        picks++;
        // The regrow timer starts at the first pick of a growth cycle.
        if (regrowAt < 0f && YardTime.Current != null)
            regrowAt = YardTime.Current.GameMinutes + YardTuning.Current.berries.berryRegrowDays * 1440f;
        if (body != null && bareSprite != null) body.sprite = bareSprite;
    }

    void DropBerries()
    {
        YardTuning.BerriesGroup b = YardTuning.Current.berries;
        int lo = Mathf.Max(0, Mathf.Min(b.berriesMin, b.berriesMax));
        int hi = Mathf.Max(b.berriesMin, b.berriesMax);
        int count = Random.Range(lo, hi + 1);
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        Vector2 origin = (Vector2)transform.position + Vector2.up * (tile * 0.2f);
        for (int i = 0; i < count; i++)
        {
            float ang = 120f + 70f * i + Random.Range(-24f, 24f);
            float rad = ang * Mathf.Deg2Rad;
            YardTwig.Spawn(origin, new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)), "berries", "Items/Berries", 0.4f);
        }
    }

    void Regrow()
    {
        picks = 0;
        regrowAt = -1f;
        if (body != null && berrySprite != null) body.sprite = berrySprite;
    }

    public static YardBush UnderCursor()
    {
        Camera cam = Camera.main;
        if (cam == null) return null;
        Vector3 world = cam.ScreenToWorldPoint(Input.mousePosition);
        Vector2 point = new Vector2(world.x, world.y);
        YardBush best = null;
        int bestOrder = int.MinValue;
        foreach (YardBush bush in Object.FindObjectsOfType<YardBush>())
        {
            if (bush == null || bush.dying) continue;
            SpriteRenderer sr = bush.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) continue;
            Bounds b = sr.bounds;
            if (point.x < b.min.x || point.x > b.max.x || point.y < b.min.y || point.y > b.max.y) continue;
            // Prefer the bush drawn in front.
            if (best == null || sr.sortingOrder > bestOrder)
            {
                best = bush;
                bestOrder = sr.sortingOrder;
            }
        }
        return best;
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
        if (berry && regrowAt >= 0f && YardTime.Current != null && YardTime.Current.GameMinutes >= regrowAt)
            Regrow();
        if (flash > 0f)
        {
            flash -= Time.deltaTime;
            body.color = new Color(0.78f, 1f, 0.7f, body.color.a);
        }
        else body.color = new Color(1f, 1f, 1f, body.color.a);
    }
}
