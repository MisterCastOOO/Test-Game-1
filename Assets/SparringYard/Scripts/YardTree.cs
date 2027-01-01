using UnityEngine;

public class YardTree : MonoBehaviour
{
    void OnEnable()
    {
        YardSolids.Add(YardSolids.Trees, this);
    }

    void OnDisable()
    {
        YardSolids.Remove(YardSolids.Trees, this);
    }

    const float FrameTime = 0.07f;

    int left;
    int logsLeft;
    float flash;
    int frame;
    float frameT;
    bool dying;
    bool down;
    bool fallLeft;
    bool stumpMade;
    Vector3 planted;
    SpriteRenderer body;
    YardShake shake;
    Sprite[] fall;
    Vector3 standScale;

    public bool Down { get { return down; } }
    public bool IsFalling { get { return dying; } }
    public bool FallLeft { get { return fallLeft; } }
    public int LogsLeft { get { return logsLeft; } }
    public bool IsCleared { get { return down && logsLeft <= 0; } }
    public int FallFrame { get { return frame; } }
    public int FallFrameCount { get { return fall != null ? fall.Length : 0; } }

    public void RestoreFelled(bool leftSide, int remainingLogs)
    {
        dying = true;
        down = true;
        left = 0;
        fallLeft = leftSide;
        logsLeft = Mathf.Max(1, remainingLogs);
        if (body != null) body.flipX = fallLeft;
        frame = fall != null && fall.Length > 0 ? fall.Length - 1 : 0;
        if (body != null && fall != null && fall.Length > 0 && fall[frame] != null)
            body.sprite = fall[frame];
        SpawnStump();
        Settle();
    }

    public void RestoreStumpOnly()
    {
        SpawnStump();
        Destroy(gameObject);
    }

    void Awake()
    {
        left = YardTuning.Current.gathering.pineHits;
        logsLeft = YardTuning.Current.gathering.felledPineHits;
        body = GetComponent<SpriteRenderer>();
        planted = transform.position;
        standScale = transform.localScale;
        shake = gameObject.AddComponent<YardShake>();
        fall = new Sprite[9];
        for (int i = 0; i < fall.Length; i++)
            fall[i] = Resources.Load<Sprite>("World/PineFall/f" + i);
    }

    // Returns true only when the chop actually damaged the tree or fallen log.
    public bool Chop()
    {
        if (down)
        {
            if (logsLeft <= 0) return false;
            logsLeft--;
            YardSkills.Gain(YardSkill.Woodcutting);
            YardHitFeedback.OnHit(transform.position, "tree");
            flash = 0.12f;
            if (shake != null) shake.Kick();
            if (logsLeft > 0) return true;
            DropLogs();
            Destroy(gameObject);
            return true;
        }
        if (dying || left <= 0) return false;
        left--;
        YardSkills.Gain(YardSkill.Woodcutting);
        YardHitFeedback.OnHit(transform.position, "tree");
        flash = 0.12f;
        if (left > 0)
        {
            if (shake != null) shake.Kick();
            return true;
        }
        dying = true;
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        // The clip falls to the right. Flip it when the player is on that side.
        fallLeft = player != null && player.Feet().x > transform.position.x;
        if (body != null) body.flipX = fallLeft;
        frame = 0;
        frameT = 0f;
        if (fall[0] != null && body != null) body.sprite = fall[0];
        return true;
    }

    public Bounds FallenBody()
    {
        float wpp = body != null && body.bounds.size.y > 0.001f ? body.bounds.size.y / 256f : 0.01f;
        float leftPx = fallLeft ? -120f : -102f;
        float rightPx = fallLeft ? 102f : 120f;
        Vector3 origin = transform.position;
        var box = new Bounds();
        box.SetMinMax(
            new Vector3(origin.x + leftPx * wpp, origin.y + 6f * wpp, origin.z),
            new Vector3(origin.x + rightPx * wpp, origin.y + 78f * wpp, origin.z));
        return box;
    }

    void SpawnStump()
    {
        if (stumpMade) return;
        stumpMade = true;
        Sprite sprite = Resources.Load<Sprite>("World/PineStump");
        if (sprite == null) return;
        var go = new GameObject("Stump");
        if (transform.parent != null) go.transform.SetParent(transform.parent, false);
        go.transform.position = planted;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        float world = sprite.rect.height / Mathf.Max(1f, sprite.pixelsPerUnit);
        float s = (tile * 0.82f) / Mathf.Max(0.0001f, world);
        go.transform.localScale = new Vector3(s, s, 1f);
        YardStump stump = go.AddComponent<YardStump>();
        YardCozyArt.AttachProp(go, "stump");
        YardChunks.RegisterStump(stump, planted);
    }

    void Update()
    {
        if (body == null) return;
        if (dying && !down)
        {
            frameT += Time.deltaTime;
            while (frameT >= FrameTime && frame < fall.Length - 1)
            {
                frameT -= FrameTime;
                frame++;
                if (fall[frame] != null) body.sprite = fall[frame];
                if (frame == 6) SpawnStump();
            }
            if (frame >= fall.Length - 1)
            {
                down = true;
                SpawnStump();
            }
        }
        if (dying) Settle();
        if (flash > 0f)
        {
            flash -= Time.deltaTime;
            body.color = new Color(1f, 0.72f, 0.55f, body.color.a);
        }
        else body.color = new Color(1f, 1f, 1f, body.color.a);
    }

    void DropLogs()
    {
        Vector2 origin = FallenBody().center;
        for (int i = 0; i < YardTuning.Current.gathering.felledPineLogs; i++)
        {
            float ang = 50f * i + Random.Range(-18f, 18f);
            float rad = ang * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            if (dir.y < 0.25f) dir.y = 0.35f;
            YardTwig.Spawn(origin, dir.normalized, "log", "Items/Log", 0.85f);
        }
    }

    // The clip keeps the trunk on the pivot. Slide it as it tips so the
    // root end finishes just beside the stump, on the side it fell.
    void Settle()
    {
        float along = frame <= 2 ? 0f : Mathf.Clamp01((frame - 2) / 6f);
        if (down) along = 1f;
        float grow = Mathf.Lerp(1f, 1.18f, along);
        transform.localScale = standScale * grow;
        float wpp = body.bounds.size.y > 0.001f ? body.bounds.size.y / 256f : 0.01f;
        float dir = fallLeft ? -1f : 1f;
        Vector3 p = planted;
        // The cozy fallen log is centred on its pivot, so keep it on the trunk base.
        if (!YardCozyArt.Enabled) p.x += dir * 124f * along * wpp;
        transform.position = p;
    }
}

public class YardStump : MonoBehaviour
{
    void OnEnable()
    {
        YardSolids.Add(YardSolids.Stumps, this);
    }

    void OnDisable()
    {
        YardSolids.Remove(YardSolids.Stumps, this);
    }

    SpriteRenderer body;

    void Awake()
    {
        body = GetComponent<SpriteRenderer>();
    }

    void LateUpdate()
    {
        if (body != null && body.sprite != null)
            body.sortingOrder = YardFit.FootOrder(body.bounds.min.y) + 3;
    }
}
