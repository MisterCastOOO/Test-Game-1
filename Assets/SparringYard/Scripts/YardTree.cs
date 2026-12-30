using UnityEngine;

public class YardTree : MonoBehaviour
{
    const float FrameTime = 0.07f;

    int left = 3;
    float flash;
    int frame;
    float frameT;
    bool dying;
    bool down;
    bool fallLeft;
    bool stumpMade;
    SpriteRenderer body;
    YardShake shake;
    Sprite[] fall;

    public bool Down { get { return down; } }

    void Awake()
    {
        body = GetComponent<SpriteRenderer>();
        shake = gameObject.AddComponent<YardShake>();
        fall = new Sprite[9];
        for (int i = 0; i < fall.Length; i++)
            fall[i] = Resources.Load<Sprite>("World/PineFall/f" + i);
    }

    public void Chop()
    {
        if (dying || left <= 0) return;
        left--;
        flash = 0.12f;
        if (shake != null) shake.Kick();
        if (left > 0) return;
        dying = true;
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        // The clip falls to the right. Flip it when the player is on that side.
        fallLeft = player != null && player.Feet().x > transform.position.x;
        if (body != null) body.flipX = fallLeft;
        frame = 0;
        frameT = 0f;
        if (fall[0] != null && body != null) body.sprite = fall[0];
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
        go.transform.position = transform.position;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        float world = sprite.rect.height / Mathf.Max(1f, sprite.pixelsPerUnit);
        float s = (tile * 0.7f) / Mathf.Max(0.0001f, world);
        go.transform.localScale = new Vector3(s, s, 1f);
        go.AddComponent<YardStump>();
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
        if (down) return;
        if (flash > 0f)
        {
            flash -= Time.deltaTime;
            body.color = new Color(1f, 0.72f, 0.55f, body.color.a);
        }
        else body.color = new Color(1f, 1f, 1f, body.color.a);
    }
}

public class YardStump : MonoBehaviour
{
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
