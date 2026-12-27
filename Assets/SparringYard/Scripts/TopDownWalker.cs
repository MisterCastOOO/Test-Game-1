using UnityEngine;

public static class YardFit
{
    // One grass diamond in the ground image. 64px = a 3 foot tile.
    public const float TilePixels = 64f;

    public static float TileWorld()
    {
        SpriteRenderer ground = null;
        float biggest = 0f;
        foreach (var r in Object.FindObjectsOfType<SpriteRenderer>())
        {
            if (r.sprite == null) continue;
            string n = r.sprite.name.ToLower();
            if (n.Contains("ground") || r.gameObject.name == "Yard")
            {
                ground = r;
                break;
            }
            float area = r.sprite.rect.width * r.sprite.rect.height;
            if (area > biggest)
            {
                biggest = area;
                ground = r;
            }
        }
        if (ground == null || ground.sprite == null) return 1f;
        return TilePixels / ground.sprite.pixelsPerUnit * ground.transform.lossyScale.x;
    }

    // visibleFraction is the opaque part of the sprite canvas (feet to the top of the head).
    public static void FitHeight(Transform root, Sprite sprite, float visibleFraction)
    {
        if (sprite == null) return;
        float visible = sprite.bounds.size.y * visibleFraction;
        if (visible < 0.0001f) return;
        float s = (TileWorld() * 2f) / visible;
        root.localScale = new Vector3(s, s, 1f);
    }
}

public class TopDownWalker : MonoBehaviour
{
    public Sprite[] down;
    public Sprite[] left;
    public Sprite[] right;
    public Sprite[] up;
    public float speed = 3.6f;

    Transform visual;
    SpriteRenderer body;
    float walkT;
    Vector2 aim = Vector2.right;
    float tile;

    void Awake()
    {
        visual = transform.Find("Visual");
        body = visual.GetComponent<SpriteRenderer>();
    }

    void Start()
    {
        tile = YardFit.TileWorld();
        if (body.sprite != null) YardFit.FitHeight(transform, body.sprite, 0.84f);
        speed = tile * 1.6f;
    }

    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        cam.orthographic = true;
        cam.orthographicSize = tile * 8f;
        Vector3 p = transform.position;
        cam.transform.position = new Vector3(p.x, p.y, -10f);
    }

    void Update()
    {
        float x = 0f;
        float y = 0f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) y += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) y -= 1f;

        Vector2 move = new Vector2(x, y);
        if (move.sqrMagnitude > 1f) move.Normalize();

        bool moving = move.sqrMagnitude > 0.01f;
        if (moving)
        {
            transform.position += (Vector3)(move * speed * Time.deltaTime);
            walkT += Time.deltaTime;
            aim = move;
        }
        else if (Camera.main != null)
        {
            Vector3 world = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            Vector2 toMouse = (Vector2)world - (Vector2)transform.position;
            if (toMouse.sqrMagnitude > 0.01f) aim = toMouse;
        }

        float step = moving ? Mathf.Sin(walkT * Mathf.PI * 8f) : 0f;
        float bodyH = body.sprite != null ? body.sprite.bounds.size.y : 1f;
        visual.localPosition = new Vector3(step * bodyH * 0.04f, Mathf.Abs(step) * bodyH * 0.03f, 0f);
        visual.localRotation = Quaternion.Euler(0f, 0f, step * 4f);

        Sprite[] set = Pick(aim);
        if (set != null && set.Length > 0)
        {
            int frame = moving ? Mathf.FloorToInt(walkT * 9f) % set.Length : 0;
            body.sprite = set[frame];
        }
    }

    public Vector2 AimDirection()
    {
        return aim.sqrMagnitude > 0.001f ? aim.normalized : Vector2.right;
    }

    Sprite[] Pick(Vector2 a)
    {
        if (Mathf.Abs(a.y) >= Mathf.Abs(a.x)) return a.y >= 0f ? up : down;
        return a.x >= 0f ? right : left;
    }
}
