using UnityEngine;

public class PracticeDummy : MonoBehaviour
{
    public int hp = 60;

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
            YardFit.FitPixels(transform, body.transform, 42f, body.sprite.pixelsPerUnit);
        }
        else if (body != null && body.sprite != null)
        {
            YardFit.FitPixels(transform, body.transform, body.sprite.rect.height * 0.84f, body.sprite.pixelsPerUnit);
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
        flash = 0.12f;
        hitT = 0.001f;
    }

#if UNITY_EDITOR
    void OnEnable()
    {
        if (Application.isPlaying) return;
        UnityEditor.EditorApplication.delayCall += ApplyEditorSprite;
    }

    void ApplyEditorSprite()
    {
        if (this == null || Application.isPlaying) return;
        if (body == null) body = GetComponent<SpriteRenderer>();
        if (body == null) return;
        PixelLibrary.Load();
        Sprite idle = PixelLibrary.Single("dummy/idle/south");
        if (idle == null || body.sprite == idle) return;
        body.sprite = idle;
        UnityEditor.EditorUtility.SetDirty(body);
    }
#endif
}
