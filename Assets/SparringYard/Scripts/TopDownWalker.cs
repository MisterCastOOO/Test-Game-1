using UnityEngine;

public class TopDownWalker : MonoBehaviour
{
    public Sprite[] down;
    public Sprite[] left;
    public Sprite[] right;
    public Sprite[] up;
    public float speed = 0.8f;

    Transform visual;
    SpriteRenderer body;
    float walkT;
    Vector2 aim = Vector2.right;

    void Awake()
    {
        visual = transform.Find("Visual");
        body = visual.GetComponent<SpriteRenderer>();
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

        visual.localPosition = Vector3.zero;
        visual.localRotation = Quaternion.identity;

        Sprite[] set = Pick(aim);
        if (set != null && set.Length > 0)
        {
            // Four frames, two steps. 8 frames a second keeps the feet with this speed.
            int frame = moving ? Mathf.FloorToInt(walkT * 8f) % set.Length : 0;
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
