using UnityEngine;

public class YardTwig : MonoBehaviour
{
    const float FirstHop = 0.42f;
    const float SecondHop = 0.68f;

    SpriteRenderer body;
    Vector2 ground;
    Vector2 vel;
    float age;
    float spin;
    float tile = 1f;
    float retry;
    bool flying;
    string itemId = "twig";
    // Kept if a used tool is dropped on the ground.
    public int durability = -1;

    public static void Spawn(Vector2 origin, Vector2 dir)
    {
        Spawn(origin, dir, "twig", "Items/Twig", 0.55f);
    }

    public static void Spawn(Vector2 origin, Vector2 dir, string id, string spritePath, float lengthTiles, int durability = -1)
    {
        Sprite sprite = Resources.Load<Sprite>(spritePath);
        if (sprite == null) sprite = Fallback();
        var go = new GameObject(id);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        if (sprite != null)
        {
            float world = sprite.rect.width / Mathf.Max(1f, sprite.pixelsPerUnit);
            float s = (tile * lengthTiles) / Mathf.Max(0.0001f, world);
            go.transform.localScale = new Vector3(s, s, 1f);
        }
        var twig = go.AddComponent<YardTwig>();
        twig.itemId = id;
        twig.durability = durability;
        twig.Begin(origin, dir, tile, sr);
    }

    static Sprite Fallback()
    {
        var tex = new Texture2D(28, 8, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        var pixels = new Color[28 * 8];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color(0.48f, 0.31f, 0.16f, 1f);
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, 28f, 8f), new Vector2(0.5f, 0.5f), 64f);
    }

    void Begin(Vector2 origin, Vector2 dir, float tileSize, SpriteRenderer sr)
    {
        tile = tileSize;
        body = sr;
        ground = origin;
        vel = dir.normalized * Random.Range(1.7f, 2.7f) * tile;
        spin = Random.Range(-320f, 320f);
        transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        transform.position = ground;
    }

    void Update()
    {
        age += Time.deltaTime;
        if (retry > 0f) retry -= Time.deltaTime;
        float hop = 0f;
        if (age < FirstHop)
        {
            hop = Mathf.Sin(age / FirstHop * Mathf.PI) * tile * 0.55f;
            ground += vel * Time.deltaTime;
            vel = Vector2.Lerp(vel, Vector2.zero, Time.deltaTime * 2.4f);
            transform.Rotate(0f, 0f, spin * Time.deltaTime);
        }
        else if (age < SecondHop)
        {
            float u = (age - FirstHop) / (SecondHop - FirstHop);
            hop = Mathf.Sin(u * Mathf.PI) * tile * 0.16f;
            ground += vel * Time.deltaTime;
            vel = Vector2.Lerp(vel, Vector2.zero, Time.deltaTime * 7f);
            spin = Mathf.Lerp(spin, 0f, Time.deltaTime * 10f);
            transform.Rotate(0f, 0f, spin * Time.deltaTime);
        }

        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        if (!flying && retry <= 0f && age >= SecondHop && player != null)
        {
            if (Vector2.Distance(ground, player.Feet()) <= tile * 1.5f)
                flying = true;
        }

        if (flying && player != null)
        {
            Vector2 target = player.Feet() + Vector2.up * (tile * 0.35f);
            ground = Vector2.MoveTowards(ground, target, tile * 8f * Time.deltaTime);
            hop = Mathf.Max(hop, tile * 0.12f);
            if (Vector2.Distance(ground, target) <= tile * 0.18f)
            {
                YardPack pack = Object.FindObjectOfType<YardPack>();
                if (pack != null && (YardDurability.IsTool(itemId) ? pack.GiveDurable(itemId, 1, durability) : pack.Give(itemId, 1)))
                {
                    Destroy(gameObject);
                    return;
                }
                flying = false;
                retry = 0.45f;
                hop = 0f;
            }
        }

        transform.position = ground + Vector2.up * hop;
        if (body != null)
            body.sortingOrder = YardFit.FootOrder(ground.y) + (hop > 0.02f ? 6 : 0);
    }
}
