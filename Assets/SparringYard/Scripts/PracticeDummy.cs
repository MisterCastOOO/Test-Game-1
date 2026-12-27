using UnityEngine;

public class PracticeDummy : MonoBehaviour
{
    public int hp = 60;
    public Sprite[] frames;

    SpriteRenderer body;
    float flash;
    float down;
    int maxHp;

    void Awake()
    {
        body = GetComponent<SpriteRenderer>();
        maxHp = hp;
    }

    void Start()
    {
        if (body.sprite != null) YardFit.FitHeight(transform, body.sprite, 0.84f);
        var col = GetComponent<CircleCollider2D>();
        if (col != null)
        {
            float tile = YardFit.TileWorld();
            col.radius = (tile * 0.42f) / Mathf.Max(0.001f, transform.localScale.x);
        }
    }

    void Update()
    {
        if (frames != null && frames.Length > 0 && down <= 0f)
            body.sprite = frames[Mathf.FloorToInt(Time.time * 3f) % frames.Length];

        if (flash > 0f)
        {
            flash -= Time.deltaTime;
            body.color = Color.white;
        }
        else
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

        if (flash > 0f) body.color = new Color(1f, 0.85f, 0.7f);
    }

    public void Hit(int amount)
    {
        if (down > 0f) return;
        hp = Mathf.Max(0, hp - amount);
        flash = 0.12f;
        if (hp <= 0) down = 1.8f;
    }
}
