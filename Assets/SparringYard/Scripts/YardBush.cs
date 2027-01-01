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
    YardShake shake;

    // Hand picking. picks counts finished picks since the bush last grew back.
    // regrowAt is the clock time (game minutes) when it grows back, or -1 if no timer runs.
    int picks;
    float regrowAt = -1f;
    Sprite fullSprite;
    Sprite pickedSprite;

    // Berry bushes (about 1 in 3). A berry bush gives berries when picked, once per growth,
    // and then looks bare. After that it can still be picked for twigs and thatch like a
    // normal bush. It stays in place and grows its berries back when its regrow timer ends.
    bool berry;
    Sprite berrySprite;
    Sprite bareSprite;

    // How close the player must stand to pick, in tiles (feet to the bush's base).
    public const float ReachTiles = 1.8f;

    protected virtual void Awake()
    {
        left = YardTuning.Current.gathering.bushHits;
        body = GetComponent<SpriteRenderer>();
        shake = gameObject.AddComponent<YardShake>();
        if (body != null) fullSprite = body.sprite;
        pickedSprite = Resources.Load<Sprite>("World/BushPicked");
        // Native size at 64 pixels per unit. The bottom-center pivot keeps the base planted.
        transform.localScale = Vector3.one;
    }

    public bool Dying { get { return dying; } }
    public int Picks { get { return picks; } }

    // A depleted bush cannot be picked until it regrows, but it can still be broken.
    public virtual bool CanPick
    {
        get
        {
            if (dying) return false;
            // A berry bush gives its berries first, then can be picked for twigs and thatch
            // the same way as a normal bush (the same number of picks per growth).
            if (berry) return picks < BerryPicks() + MaterialPicks();
            return picks < MaterialPicks();
        }
    }

    public bool IsBerry { get { return berry; } }

    static int BerryPicks() { return Mathf.Max(1, YardTuning.Current.berries.berryPicksPerGrowth); }
    static int MaterialPicks() { return Mathf.Max(1, YardTuning.Current.picking.picksPerGrowth); }

    // Called by YardScatter when the bush is placed.
    public void MakeBerry()
    {
        berry = true;
        berrySprite = Resources.Load<Sprite>("World/BerryBush");
        bareSprite = Resources.Load<Sprite>("World/BerryBushBare");
        ShowFullLook();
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
    }

    // Right-click menu. Only offers Pick while the bush can still be picked.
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

    // The pick finished. Give this pick's yield and count it.
    public void FinishPick()
    {
        if (!CanPick) return;
        GivePicked(picks);
        picks++;
        // The regrow timer starts at the first pick of a growth cycle.
        if (regrowAt < 0f && YardTime.Current != null)
            regrowAt = YardTime.Current.GameMinutes + RegrowDays * 1440f;
        ShowPickedLook();
    }

    protected virtual float RegrowDays
    {
        get { return berry ? YardTuning.Current.berries.berryRegrowDays : YardTuning.Current.picking.bushRegrowDays; }
    }

    // First pick gives twigs, every later pick in the cycle gives thatch.
    protected virtual void GivePicked(int pickIndex)
    {
        if (berry && pickIndex >= BerryPicks())
        {
            // Berries are gone: the next picks give twigs, then thatch, like a normal bush.
            pickIndex -= BerryPicks();
        }
        else if (berry)
        {
            YardTuning.BerriesGroup b = YardTuning.Current.berries;
            int lo = Mathf.Max(0, Mathf.Min(b.berriesMin, b.berriesMax));
            int hi = Mathf.Max(b.berriesMin, b.berriesMax);
            DropSome("berries", "Items/Berries", 0.4f, Random.Range(lo, hi + 1), 120f);
            return;
        }
        YardTuning.PickingGroup p = YardTuning.Current.picking;
        if (pickIndex == 0) DropSome("twig", "Items/Twig", 0.55f, p.firstPickTwigs, 120f);
        else DropSome("thatch", "Items/Thatch", 0.45f, p.laterPickThatch, 90f);
    }

    protected void DropSome(string id, string spritePath, float lengthTiles, int count, float startAng)
    {
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        Vector2 origin = (Vector2)transform.position + Vector2.up * (tile * 0.2f);
        for (int i = 0; i < count; i++)
        {
            float ang = startAng + 70f * i + Random.Range(-24f, 24f);
            float rad = ang * Mathf.Deg2Rad;
            YardTwig.Spawn(origin, new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)), id, spritePath, lengthTiles);
        }
    }

    protected virtual void ShowPickedLook()
    {
        if (berry)
        {
            if (body != null && picks > 0 && bareSprite != null) body.sprite = bareSprite;
            return;
        }
        if (body != null && picks > 0 && pickedSprite != null) body.sprite = pickedSprite;
    }

    protected virtual void ShowFullLook()
    {
        if (berry)
        {
            if (body != null && berrySprite != null) body.sprite = berrySprite;
            return;
        }
        if (body != null && fullSprite != null) body.sprite = fullSprite;
    }

    protected Sprite FullSprite { get { return fullSprite; } }
    protected SpriteRenderer Body { get { return body; } }

    void Regrow()
    {
        picks = 0;
        regrowAt = -1f;
        ShowFullLook();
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

    protected virtual void LateUpdate()
    {
        if (body != null && body.sprite != null)
            body.sortingOrder = YardFit.FootOrder(body.bounds.min.y);
    }

    protected virtual void Update()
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
        if (regrowAt >= 0f && YardTime.Current != null && YardTime.Current.GameMinutes >= regrowAt)
            Regrow();
        if (flash > 0f)
        {
            flash -= Time.deltaTime;
            body.color = new Color(0.78f, 1f, 0.7f, body.color.a);
        }
        else body.color = new Color(1f, 1f, 1f, body.color.a);
    }
}
