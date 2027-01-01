using System.Collections.Generic;
using UnityEngine;

public class SkeletonEnemy : MonoBehaviour
{
    public int maxHealth = 80;
    public int Health { get; private set; }
    public bool Alive { get { return Health > 0; } }

    const float BodyPixels = 44f;
    // Read from the tuning table (combat.skeletonAttackSeconds).
    static float AttackLength { get { return YardTuning.Current.combat.skeletonAttackSeconds; } }

    SpriteRenderer body;
    Transform barBack;
    Transform barFill;
    TopDownWalker player;
    float tile;
    float animT;
    float attackT;
    float cooldown;
    float flash;
    float dieT;
    // Starts unaware; a player who is not sneaking is noticed right away, as before.
    bool aware;
    bool struck;
    string facing = "south";
    string anim = "idle";

    static readonly Dictionary<string, Sprite[]> clips = new Dictionary<string, Sprite[]>();
    static bool loaded;
    static Sprite barSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Spawn()
    {
    }

    void Start()
    {
        maxHealth = YardTuning.Current.combat.skeletonMaxHealth;
        Health = maxHealth;
        body = GetComponent<SpriteRenderer>();
        LoadClips();
        player = Object.FindObjectOfType<TopDownWalker>();
        tile = YardFit.TileWorld();
        if (player != null)
            transform.position = player.transform.position + new Vector3(tile * 3.4f, tile * 2.2f, 0f);
        BuildBar();
        Show("idle", "south", 0);
        FixCollider();
    }

    void Update()
    {
        if (player == null) player = Object.FindObjectOfType<TopDownWalker>();
        tile = Mathf.Max(0.0001f, YardFit.TileWorld());

        if (flash > 0f)
        {
            flash -= Time.deltaTime;
            if (body != null) body.color = new Color(1f, 0.65f, 0.65f);
        }
        else if (body != null)
        {
            body.color = Alive ? Color.white : new Color(0.65f, 0.65f, 0.65f);
        }

        if (!Alive)
        {
            dieT += Time.deltaTime;
            PlayDeath();
            HideBar();
            return;
        }

        if (YardSleep.IsSafeInShelter) return;
        Vector2 to = player != null ? (Vector2)player.transform.position - (Vector2)transform.position : Vector2.down;
        float dist = to.magnitude;
        if (to.sqrMagnitude > 0.0001f) facing = PixelLibrary.Facing(to);

        float reach = tile * 1.35f;
        // Sneaking (card/sneaking): a sneaking player is only noticed within the skeleton's
        // detection range, read through the shared hook. A player who is not sneaking is
        // noticed from any distance, as before. Once noticed, the skeleton keeps chasing
        // until the player gets away past the lose-interest distance.
        if (player != null && player.Alive)
        {
            YardTuning.SneakGroup sneakTune = YardTuning.Current.sneak;
            if (!aware)
            {
                if (!YardSneak.IsSneaking || YardDetection.NoticesPlayer(transform.position, sneakTune.skeletonDetectionTiles))
                    aware = true;
            }
            else if (YardSneak.IsSneaking && dist > tile * Mathf.Max(sneakTune.skeletonDetectionTiles, sneakTune.skeletonLoseInterestTiles))
            {
                aware = false;
            }
        }
        bool seesPlayer = player != null && player.Alive && aware;
        if (attackT > 0f)
        {
            float prev = attackT;
            attackT += Time.deltaTime;
            anim = "attack";
            if (!struck && prev < AttackLength * 0.55f && attackT >= AttackLength * 0.55f)
            {
                struck = true;
                if (player != null && player.Alive && dist <= tile * 1.6f)
                    player.CombatHit(YardTuning.Current.combat.skeletonDamage, transform.position);
            }
            if (attackT >= AttackLength)
            {
                attackT = 0f;
                struck = false;
                cooldown = YardTuning.Current.combat.skeletonCooldownSeconds;
            }
        }
        else if (seesPlayer && dist > reach)
        {
            bool run = dist > tile * 3.2f;
            float pace = run ? tile * 1.25f : tile * 0.85f;
            Vector2 step = to / dist * pace * Time.deltaTime;
            float room = dist - reach;
            if (step.magnitude > room) step = to / dist * room;
            transform.position += (Vector3)step;
            transform.position = YardBuild.PushOutOfBuildings(transform.position, tile * 0.04f);
            anim = run ? "run" : "walk";
            animT += Time.deltaTime;
            cooldown = Mathf.Max(0f, cooldown - Time.deltaTime);
        }
        else if (seesPlayer && cooldown <= 0f)
        {
            attackT = 0.001f;
            struck = false;
            anim = "attack";
        }
        else
        {
            cooldown = Mathf.Max(0f, cooldown - Time.deltaTime);
            anim = "idle";
            animT += Time.deltaTime;
        }

        Show(anim, facing, FrameIndex());
        KeepOffDummy();
        FixCollider();
        PlaceBar();
    }

    void LateUpdate()
    {
        SortAgainstPlayer();
    }

    int FrameIndex()
    {
        Sprite[] set = Clip(anim, facing);
        if (set.Length == 0) return 0;
        if (anim == "attack")
            return Mathf.Clamp(Mathf.FloorToInt(attackT / AttackLength * set.Length), 0, set.Length - 1);
        float fps = anim == "run" ? 12f : anim == "walk" ? 8f : 5f;
        return Mathf.FloorToInt(animT * fps) % set.Length;
    }

    void Show(string which, string dir, int frame)
    {
        if (body == null) return;
        Sprite[] set = Clip(which, dir);
        if (set.Length == 0) set = Clip("idle", dir);
        if (set.Length == 0) return;
        body.sprite = set[Mathf.Clamp(frame, 0, set.Length - 1)];
        if (body.sprite != null)
            YardFit.FitPixels(transform, body.transform, BodyPixels, body.sprite.pixelsPerUnit);
    }

    void FixCollider()
    {
        var col = GetComponent<CircleCollider2D>();
        if (col == null) return;
        col.radius = (tile * 0.32f) / Mathf.Max(0.001f, transform.lossyScale.x);
    }

    void BuildBar()
    {
        barBack = MakeBar("BarBack", new Color(0.16f, 0.05f, 0.05f, 1f));
        barFill = MakeBar("BarFill", new Color(0.80f, 0.13f, 0.11f, 1f));
    }

    Transform MakeBar(string name, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = BarSprite();
        sr.color = color;
        sr.sortingOrder = 400;
        return go.transform;
    }

    static Sprite BarSprite()
    {
        if (barSprite != null) return barSprite;
        var tex = new Texture2D(1, 1);
        tex.filterMode = FilterMode.Point;
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        barSprite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0f, 0.5f), 1f);
        return barSprite;
    }

    void PlaceBar()
    {
        if (barBack == null) return;
        float s = Mathf.Max(0.001f, transform.lossyScale.x);
        float width = tile * 0.72f / s;
        float height = tile * 0.07f / s;
        float y = tile * 1.25f / s;
        float frac = maxHealth <= 0 ? 0f : Mathf.Clamp01((float)Health / maxHealth);
        barBack.localPosition = new Vector3(-width * 0.5f, y, 0f);
        barBack.localScale = new Vector3(width, height, 1f);
        barFill.localPosition = barBack.localPosition;
        barFill.localScale = new Vector3(Mathf.Max(0.0001f, width * frac), height * 0.62f, 1f);
    }

    void HideBar()
    {
        if (barBack != null) barBack.gameObject.SetActive(false);
        if (barFill != null) barFill.gameObject.SetActive(false);
    }

    void PlayDeath()
    {
        if (body == null) return;
        transform.rotation = Quaternion.identity;
        Sprite[] set = Clip("die", facing);
        if (set.Length == 0) set = Clip("idle", facing);
        if (set.Length == 0) return;
        int frame = Mathf.Clamp(Mathf.FloorToInt(dieT / 0.9f * set.Length), 0, set.Length - 1);
        body.sprite = set[frame];
        if (body.sprite != null)
            YardFit.FitPixels(transform, body.transform, BodyPixels, body.sprite.pixelsPerUnit);
        body.color = Color.white;
    }

    void SortAgainstPlayer()
    {
        if (body == null) return;
        if (!Alive)
        {
            Vector3 dead = transform.position;
            transform.position = new Vector3(dead.x, dead.y, 0f);
            body.sortingOrder = -5;
            return;
        }
        if (body.sprite == null || player == null) return;
        float foot = transform.position.y - tile;
        int order = YardFit.FootOrder(foot);

        PracticeDummy dummy = Object.FindObjectOfType<PracticeDummy>();
        if (dummy != null)
        {
            float dummyFoot = dummy.transform.position.y;
            foreach (SpriteRenderer sr in dummy.GetComponentsInChildren<SpriteRenderer>())
            {
                if (sr.sprite == null) continue;
                dummyFoot = Mathf.Min(dummyFoot, sr.bounds.min.y);
            }
            int dummyOrder = YardFit.FootOrder(dummyFoot);
            bool frontOfDummy = foot < dummyFoot - tile * 0.08f;
            if (!frontOfDummy) order = Mathf.Min(order, dummyOrder - 2);
            else order = Mathf.Max(order, dummyOrder + 2);
        }

        Vector3 p = transform.position;
        transform.position = new Vector3(p.x, p.y, 0f);
        body.sortingOrder = order;
        if (barBack != null)
        {
            SpriteRenderer back = barBack.GetComponent<SpriteRenderer>();
            if (back != null) back.sortingOrder = order + 1;
        }
        if (barFill != null)
        {
            SpriteRenderer fill = barFill.GetComponent<SpriteRenderer>();
            if (fill != null) fill.sortingOrder = order + 2;
        }
    }

    void KeepOffDummy()
    {
        PracticeDummy dummy = Object.FindObjectOfType<PracticeDummy>();
        if (dummy == null || tile <= 0.0001f) return;
        Vector2 away = (Vector2)transform.position - (Vector2)dummy.transform.position;
        float gap = tile * 0.9f;
        if (away.sqrMagnitude < 0.0001f) away = Vector2.left;
        if (away.magnitude < gap)
            transform.position += (Vector3)(away.normalized * (gap - away.magnitude));
    }

    public void Hit(int amount)
    {
        if (!Alive) return;
        Health = Mathf.Max(0, Health - amount);
        flash = 0.12f;
        if (!Alive)
        {
            attackT = 0f;
            var col = GetComponent<CircleCollider2D>();
            if (col != null) col.enabled = false;
            YardMind.OnKillSkeleton();
        }
    }

    static void LoadClips()
    {
        if (loaded) return;
        loaded = true;
        LoadSet("idle", "SkeletonIdle");
        LoadSet("walk", "SkeletonWalk");
        LoadSet("run", "SkeletonRun");
        LoadSet("attack", "SkeletonAttack");
        LoadSet("die", "SkeletonDie");
    }

    static void LoadSet(string anim, string folder)
    {
        string[] dirs = { "south", "south-west", "west", "north-west", "north", "north-east", "east", "south-east" };
        foreach (string d in dirs)
        {
            Sprite[] all = Resources.LoadAll<Sprite>(folder + "/" + d);
            if (all == null || all.Length == 0)
            {
                clips[anim + "/" + d] = new Sprite[0];
                continue;
            }
            System.Array.Sort(all, (a, b) => string.Compare(a.name, b.name, System.StringComparison.Ordinal));
            clips[anim + "/" + d] = all;
        }
    }

    static Sprite[] Clip(string anim, string dir)
    {
        Sprite[] set;
        if (clips.TryGetValue(anim + "/" + dir, out set) && set != null && set.Length > 0) return set;
        string[] near = { "north-east", "north-west", "south-east", "south-west", "east", "west", "south", "north" };
        foreach (string d in near)
        {
            if (clips.TryGetValue(anim + "/" + d, out set) && set != null && set.Length > 0) return set;
        }
        return new Sprite[0];
    }
}
