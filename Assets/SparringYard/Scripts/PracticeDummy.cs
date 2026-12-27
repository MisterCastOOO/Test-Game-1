using UnityEngine;

public class PracticeDummy : MonoBehaviour
{
    public int hp = 60;
    public Sprite[] frames;

    SpriteRenderer body;
    float flash;
    float down;
    float hitT;
    int maxHp;
    bool pixel;
    string facing = "south";

    void Awake()
    {
        body = GetComponent<SpriteRenderer>();
        maxHp = hp;
    }

    void Start()
    {
        PixelLibrary.Load();
        pixel = PixelLibrary.Single("dummy/idle/south") != null;
        if (pixel && body != null)
        {
            body.sprite = PixelLibrary.Single("dummy/idle/south");
            YardFit.FitPixels(transform, 42f, body.sprite.pixelsPerUnit);
        }
        else if (body != null && body.sprite != null)
        {
            YardFit.FitPixels(transform, body.sprite.rect.height * 0.84f, body.sprite.pixelsPerUnit);
        }
        var col = GetComponent<CircleCollider2D>();
        if (col != null)
        {
            float tile = YardFit.TileWorld();
            col.radius = (tile * 0.42f) / Mathf.Max(0.001f, transform.localScale.x);
        }
    }

    void Update()
    {
        var player = Object.FindObjectOfType<TopDownWalker>();
        if (player != null)
            facing = PixelLibrary.Facing((Vector2)player.transform.position - (Vector2)transform.position);

        if (pixel && body != null && down <= 0f)
        {
            if (hitT > 0f)
            {
                hitT += Time.deltaTime;
                Sprite[] hits = PixelLibrary.Clip("dummy/hit", facing);
                if (hits.Length > 0)
                {
                    int frame = Mathf.Clamp(Mathf.FloorToInt(hitT / 0.5f * hits.Length), 0, hits.Length - 1);
                    body.sprite = hits[frame];
                }
                if (hitT >= 0.5f) hitT = 0f;
            }
            else
            {
                Sprite idle = PixelLibrary.Single("dummy/idle/" + facing);
                if (idle != null) body.sprite = idle;
            }
        }
        else if (frames != null && frames.Length > 0 && down <= 0f && body != null)
        {
            body.sprite = frames[Mathf.FloorToInt(Time.time * 3f) % frames.Length];
        }

        if (flash > 0f)
        {
            flash -= Time.deltaTime;
            if (body != null) body.color = new Color(1f, 0.85f, 0.7f);
        }
        else if (body != null)
        {
            body.color = Color.white;
        }

        if (down > 0f)
        {
            down -= Time.deltaTime;
            transform.rotation = Quaternion.Euler(0f, 0f, 40f);
            if (down <= 0f)
            {
                hp = maxHp;
                transform.rotation = Quaternion.identity;
            }
        }
    }

    public void Hit(int amount)
    {
        if (down > 0f) return;
        hp = Mathf.Max(0, hp - amount);
        flash = 0.12f;
        hitT = 0.001f;
        if (hp <= 0) down = 1.8f;
    }
}
