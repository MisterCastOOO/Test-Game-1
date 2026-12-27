using System.Collections.Generic;
using UnityEngine;

public class TopDownWalker : MonoBehaviour
{
    public Sprite[] down;
    public Sprite[] left;
    public Sprite[] right;
    public Sprite[] up;

    // Not on the inspector. Unity was keeping the old fast number for the walk.
    const float WalkSpeed = 1.15f;
    const float RunSpeed = 3.6f;

    Transform visual;
    SpriteRenderer body;
    float walkT;
    float idleT;
    Vector2 aim = Vector2.right;
    SwordSwing swing;
    readonly Dictionary<string, Sprite[]> walks = new Dictionary<string, Sprite[]>();
    readonly Dictionary<string, Sprite[]> runs = new Dictionary<string, Sprite[]>();
    readonly Dictionary<string, Sprite[]> attacks = new Dictionary<string, Sprite[]>();
    readonly Dictionary<string, Sprite[]> idles = new Dictionary<string, Sprite[]>();

    static readonly string[] Dirs =
    {
        "east", "north-east", "north", "north-west",
        "west", "south-west", "south", "south-east"
    };

    void Awake()
    {
        visual = transform.Find("Visual");
        body = visual.GetComponent<SpriteRenderer>();
        swing = GetComponent<SwordSwing>();
        LoadSet("KnightWalk", walks);
        LoadSet("KnightRun", runs);
        LoadSet("KnightAttack", attacks);
        LoadSet("KnightIdle", idles);
    }

    void LoadSet(string folder, Dictionary<string, Sprite[]> into)
    {
        foreach (string dir in Dirs)
        {
            Sprite[] frames = Resources.LoadAll<Sprite>(folder + "/" + dir);
            System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            if (frames.Length > 0) into[dir] = frames;
        }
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

        bool attack =
            Input.GetKeyDown(KeyCode.Space) ||
            Input.GetKeyDown(KeyCode.J) ||
            Input.GetMouseButtonDown(0);
        bool swinging = swing != null && (swing.Swinging || attack);

        bool moving = !swinging && move.sqrMagnitude > 0.01f;
        bool running = moving && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        float pace = running ? RunSpeed : WalkSpeed;
        if (moving)
        {
            transform.position += (Vector3)(move * pace * Time.deltaTime);
            walkT += Time.deltaTime;
            aim = move;
        }
        else
        {
            idleT += Time.deltaTime;
            if (!swinging && Camera.main != null)
        {
            Vector3 world = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            Vector2 toMouse = (Vector2)world - (Vector2)transform.position;
            if (toMouse.sqrMagnitude > 0.01f) aim = toMouse;
            }
        }
        KeepOffDummy();

        visual.localPosition = Vector3.zero;
        visual.localRotation = Quaternion.identity;
        // North (higher Y) draws behind. South draws in front.
        body.sortingOrder = Mathf.Clamp(30000 - Mathf.RoundToInt(transform.position.y * 100f), 1, 32767);

        string dir = Facing(aim);
        if (swing != null && swing.Swinging && attacks.TryGetValue(dir, out Sprite[] atk) && atk.Length > 0)
        {
            int frame = Mathf.Clamp(Mathf.FloorToInt(swing.Swing01 * atk.Length), 0, atk.Length - 1);
            body.sprite = atk[frame];
            return;
        }

        if (!moving && idles.TryGetValue(dir, out Sprite[] idle) && idle.Length > 0)
        {
            int frame = Mathf.FloorToInt(idleT * 5f) % idle.Length;
            body.sprite = idle[frame];
            return;
        }

        Dictionary<string, Sprite[]> bank = running && runs.Count > 0 ? runs : walks;
        if (bank.Count > 0)
        {
            if (!bank.TryGetValue(dir, out Sprite[] set) || set.Length == 0)
                walks.TryGetValue(dir, out set);
            if (set != null && set.Length > 0)
            {
                float fps = running ? 14f : 10f;
                int frame = moving ? LoopFrame(Mathf.FloorToInt(walkT * fps), set.Length, dir, running) : 0;
                body.sprite = set[frame];
                return;
            }
        }

        Sprite[] legacy = Pick(aim);
        if (legacy != null && legacy.Length > 0)
        {
            int frame = moving ? Mathf.FloorToInt(walkT * 10f) % legacy.Length : 0;
            body.sprite = legacy[frame];
        }
    }



    int LoopFrame(int tick, int count, string dir, bool running)
    {
        if (count <= 1) return 0;
        bool ping = dir == "north" || (dir == "south" && running);
        if (!ping) return tick % count;
        int span = count - 1;
        int m = tick % (span * 2);
        return m <= span ? m : span * 2 - m;
    }

    void KeepOffDummy()
    {
        PracticeDummy dummy = Object.FindObjectOfType<PracticeDummy>();
        if (dummy == null) return;
        Vector2 away = (Vector2)transform.position - (Vector2)dummy.transform.position;
        if (away.sqrMagnitude < 0.0001f) away = Vector2.left;
        float gap = 0.55f;
        if (away.magnitude < gap)
            transform.position += (Vector3)(away.normalized * (gap - away.magnitude));
    }

    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 p = transform.position;
        cam.transform.position = new Vector3(p.x, p.y, cam.transform.position.z);
    }

    public Vector2 AimDirection()
    {
        return aim.sqrMagnitude > 0.001f ? aim.normalized : Vector2.right;
    }

    string Facing(Vector2 a)
    {
        int i = Mathf.RoundToInt(Mathf.Atan2(a.y, a.x) / (Mathf.PI / 4f));
        i = ((i % 8) + 8) % 8;
        return Dirs[i];
    }

    Sprite[] Pick(Vector2 a)
    {
        if (Mathf.Abs(a.y) >= Mathf.Abs(a.x)) return a.y >= 0f ? up : down;
        return a.x >= 0f ? right : left;
    }
}
