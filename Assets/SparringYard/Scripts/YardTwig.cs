using System.Collections.Generic;
using UnityEngine;

public partial class YardTwig : MonoBehaviour
{
    const float FirstHop = 0.42f;
    const float SecondHop = 0.68f;

    public static readonly List<YardTwig> ActiveDrops = new List<YardTwig>();

    SpriteRenderer body;
    Vector2 ground;
    Vector2 vel;
    float age;
    float spin;
    float tile = 1f;
    float retry;
    bool flying;
    bool collected;
    string itemId = "twig";
    string spritePath = "Items/Twig";
    float lengthTiles = 0.55f;
    TopDownWalker cachedPlayer;
    YardPack cachedPack;

    public string ItemId { get { return itemId; } }
    public string SpritePath { get { return spritePath; } }
    public int DroppedFill { get { return droppedFill; } }

    public bool IsCollected { get { return collected; } }
    public Vector2 GroundPos { get { return ground; } }

    void OnEnable()
    {
        if (!ActiveDrops.Contains(this)) ActiveDrops.Add(this);
    }

    void OnDestroy()
    {
        ActiveDrops.Remove(this);
    }

    public YardSave.DropData Capture()
    {
        if (droppedByPlayer)
        {
            return new YardSave.DropData
            {
                id = itemId,
                spritePath = spritePath,
                lengthTiles = lengthTiles,
                x = droppedLanding.x,
                y = droppedLanding.y,
                count = droppedCount,
                hasDurability = true,
                durability = durability,
                droppedByPlayer = true,
                hasDropFill = true,
                dropFill = droppedFill,
                waitForPlayerLeave = waitForPlayerLeave
            };
        }
        return new YardSave.DropData
        {
            id = itemId,
            spritePath = spritePath,
            lengthTiles = lengthTiles,
            x = ground.x,
            y = ground.y,
            count = 1
        };
    }

    public static YardTwig Restore(YardSave.DropData data, Transform parent = null)
    {
        if (data == null || string.IsNullOrEmpty(data.id)) return null;
        string path = !string.IsNullOrEmpty(data.spritePath) ? data.spritePath : DefaultSpritePath(data.id);
        float len = data.lengthTiles > 0.05f ? data.lengthTiles : DefaultLengthTiles(data.id);
        Sprite sprite = Resources.Load<Sprite>(path);
        if (sprite == null && data.id == "hide") sprite = YardAnimal.HideSprite();
        // Placeholder arrow art is drawn in code until an arrow sprite exists.
        if (sprite == null && data.id == "arrow") sprite = YardBow.ArrowSprite();
        if (sprite == null) sprite = Fallback();
        var go = new GameObject(data.id);
        if (parent != null) go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        float t = Mathf.Max(0.0001f, YardFit.TileWorld());
        if (sprite != null)
        {
            float world = sprite.rect.width / Mathf.Max(1f, sprite.pixelsPerUnit);
            float s = (t * len) / Mathf.Max(0.0001f, world);
            go.transform.localScale = new Vector3(s, s, 1f);
        }
        var twig = go.AddComponent<YardTwig>();
        twig.itemId = data.id;
        twig.spritePath = path;
        twig.lengthTiles = len;
        twig.durability = data.hasDurability ? data.durability : -1;
        twig.BeginSettled(new Vector2(data.x, data.y), t, sr);
        twig.RestoreDroppedData(data);
        YardCozyArt.AttachProp(go, "drop");
        return twig;
    }

    static string DefaultSpritePath(string id)
    {
        if (id == "log") return "Items/Log";
        if (id == "stone") return "Items/Stone";
        if (id == "thatch") return "Items/Thatch";
        if (id == "flint") return "Items/Flint";
        if (id == "rawmeat") return "Items/RawMeat";
        if (id == "hide") return "Items/Hide";
        if (id == "arrow") return "Items/Arrow";
        return "Items/Twig";
    }

    static float DefaultLengthTiles(string id)
    {
        if (id == "log") return 0.85f;
        if (id == "stone") return 0.42f;
        if (id == "thatch") return 0.45f;
        if (id == "flint") return 0.36f;
        if (id == "arrow") return 0.6f;
        return 0.55f;
    }

    // Kept if a used tool is dropped on the ground.
    public int durability = -1;

    public static void Spawn(Vector2 origin, Vector2 dir)
    {
        Spawn(origin, dir, "twig", "Items/Twig", 0.55f);
    }

    public static void Spawn(Vector2 origin, Vector2 dir, string id, string path, float lenTiles, int durability = -1)
    {
        Sprite sprite = Resources.Load<Sprite>(path);
        if (sprite == null && id == "hide") sprite = YardAnimal.HideSprite();
        if (sprite == null && id == "arrow") sprite = YardBow.ArrowSprite();
        if (sprite == null) sprite = Fallback();
        var go = new GameObject(id);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        if (sprite != null)
        {
            float world = sprite.rect.width / Mathf.Max(1f, sprite.pixelsPerUnit);
            float s = (tile * lenTiles) / Mathf.Max(0.0001f, world);
            go.transform.localScale = new Vector3(s, s, 1f);
        }
        var twig = go.AddComponent<YardTwig>();
        twig.itemId = id;
        twig.spritePath = path;
        twig.lengthTiles = lenTiles;
        twig.durability = durability;
        twig.Begin(origin, dir, tile, sr);
        YardCozyArt.AttachProp(go, "drop");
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
        ground = YardWorldBounds.KeepAtShore(origin);
        vel = dir.normalized * Random.Range(1.7f, 2.7f) * tile;
        spin = Random.Range(-320f, 320f);
        transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        transform.position = ground;
    }

    void BeginSettled(Vector2 pos, float tileSize, SpriteRenderer sr)
    {
        tile = tileSize;
        body = sr;
        ground = pos;
        vel = Vector2.zero;
        spin = 0f;
        age = SecondHop;
        transform.position = ground;
        if (body != null) body.sortingOrder = YardFit.FootOrder(ground.y);
    }

    void Update()
    {
        if (collected) return;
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

        if (!flying)
        {
            Vector2 shore = YardWorldBounds.KeepAtShore(ground);
            if (shore.x != ground.x || shore.y != ground.y)
            {
                ground = shore;
                vel = Vector2.zero;
            }
        }

        if (cachedPlayer == null) cachedPlayer = Object.FindObjectOfType<TopDownWalker>();
        if (!flying && retry <= 0f && age >= SecondHop && cachedPlayer != null)
        {
            float distance = Vector2.Distance(ground, cachedPlayer.Feet());
            if (droppedByPlayer)
            {
                if (!DroppedPickupBlocked(distance) && distance <= tile * DropPickupRadius)
                    flying = true;
            }
            else if (distance <= tile * 1.5f)
                flying = true;
        }

        if (flying && cachedPlayer != null)
        {
            Vector2 target = cachedPlayer.Feet() + Vector2.up * (tile * 0.35f);
            ground = Vector2.MoveTowards(ground, target, tile * 8f * Time.deltaTime);
            hop = Mathf.Max(hop, tile * 0.12f);
            if (Vector2.Distance(ground, target) <= tile * 0.18f)
            {
                if (cachedPack == null) cachedPack = Object.FindObjectOfType<YardPack>();
                bool received = false;
                if (cachedPack != null)
                {
                    if (droppedByPlayer)
                        received = cachedPack.GiveDurable(itemId, droppedCount, durability, droppedFill);
                    else
                        received = YardDurability.IsTool(itemId) ? cachedPack.GiveDurable(itemId, 1, durability) : cachedPack.Give(itemId, 1);
                }
                if (received)
                {
                    collected = true;
                    Destroy(gameObject);
                    return;
                }
                flying = false;
                retry = 0.45f;
                hop = 0f;
                if (droppedByPlayer) ground = droppedLanding;
            }
        }

        transform.position = ground + Vector2.up * hop;
        if (body != null)
            body.sortingOrder = YardFit.FootOrder(ground.y) + (hop > 0.02f ? 6 : 0);
    }
}
