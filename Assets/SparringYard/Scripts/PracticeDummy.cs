using System.Collections.Generic;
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
    string face = "south";
    TopDownWalker player;
    readonly Dictionary<string, Sprite> idle = new Dictionary<string, Sprite>();
    readonly Dictionary<string, Sprite[]> hits = new Dictionary<string, Sprite[]>();

    static readonly string[] Dirs =
    {
        "east", "north-east", "north", "north-west",
        "west", "south-west", "south", "south-east"
    };

    void Awake()
    {
        body = GetComponent<SpriteRenderer>();
        maxHp = hp;
        player = FindObjectOfType<TopDownWalker>();
        foreach (string dir in Dirs)
        {
            Sprite[] stand = Resources.LoadAll<Sprite>("DummyIdle/" + dir);
            if (stand.Length > 0) idle[dir] = stand[0];
            Sprite[] hit = Resources.LoadAll<Sprite>("DummyHit/" + dir);
            System.Array.Sort(hit, (a, b) => string.CompareOrdinal(a.name, b.name));
            if (hit.Length > 0) hits[dir] = hit;
        }
    }

    void Update()
    {
        if (player == null) player = FindObjectOfType<TopDownWalker>();
        if (player != null && hitT <= 0f && down <= 0f)
        {
            Vector2 to = (Vector2)player.transform.position - (Vector2)transform.position;
            if (to.sqrMagnitude > 0.01f) face = Facing(to);
        }

        Sprite sprite = null;
        if ((hitT > 0f || down > 0f) && hits.TryGetValue(face, out Sprite[] set) && set.Length > 0)
        {
            if (hitT > 0f)
            {
                hitT += Time.deltaTime;
                int i = Mathf.Clamp(Mathf.FloorToInt(hitT / 0.62f * set.Length), 0, set.Length - 1);
                sprite = set[i];
                if (hitT >= 0.62f) hitT = 0f;
            }
            else sprite = set[set.Length - 1];
        }
        else if (idle.TryGetValue(face, out Sprite stand)) sprite = stand;
        else if (frames != null && frames.Length > 0) sprite = frames[0];

        if (sprite != null) body.sprite = sprite;
        transform.rotation = Quaternion.identity;

        if (flash > 0f) flash -= Time.deltaTime;
        body.color = flash > 0f ? new Color(1f, 0.85f, 0.7f) : Color.white;

        if (down > 0f)
        {
            down -= Time.deltaTime;
            if (down <= 0f) hp = maxHp;
        }
    }

    public void Hit(int amount)
    {
        if (down > 0f) return;
        hp = Mathf.Max(0, hp - amount);
        flash = 0.12f;
        hitT = 0.001f;
        if (player != null)
        {
            Vector2 to = (Vector2)player.transform.position - (Vector2)transform.position;
            if (to.sqrMagnitude > 0.01f) face = Facing(to);
        }
        if (hp <= 0) down = 1.8f;
    }

    string Facing(Vector2 a)
    {
        int i = Mathf.RoundToInt(Mathf.Atan2(a.y, a.x) / (Mathf.PI / 4f));
        i = ((i % 8) + 8) % 8;
        return Dirs[i];
    }
}
