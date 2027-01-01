using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class YardScatter : MonoBehaviour
{
    readonly List<SpriteRenderer> trees = new List<SpriteRenderer>();
    readonly List<YardTree> spawnedTrees = new List<YardTree>();
    readonly List<YardBush> spawnedBushes = new List<YardBush>();
    readonly List<YardBoulder> spawnedBoulders = new List<YardBoulder>();
    readonly List<YardStone> spawnedPickups = new List<YardStone>();
    TopDownWalker player;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Spawn()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (UnityEngine.Object.FindObjectOfType<YardScatter>() != null) return;
        if (YardSave.InMenu()) return;
        var go = new GameObject("YardScatter");
        go.AddComponent<YardScatter>();
    }

    void Start()
    {
        TopDownWalker player = UnityEngine.Object.FindObjectOfType<TopDownWalker>();
        Vector3 origin = player != null ? player.transform.position : Vector3.zero;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        Bounds map = MapBounds(origin, tile);
        var rng = new System.Random(41);
        var taken = new List<Vector4>();

        Sprite tree = Resources.Load<Sprite>("World/PineStand");
        if (tree == null) tree = Resources.Load<Sprite>("World/Tree");
        if (tree == null) tree = Block(new Color(0.48f, 0.29f, 0.16f, 1f), 32, 96);
        Sprite stone = Resources.Load<Sprite>("Items/Stone");
        if (stone == null) stone = Circle(new Color(0.60f, 0.62f, 0.64f, 1f), 32);
        Sprite bush = Resources.Load<Sprite>("World/Bush");
        if (bush == null) bush = Block(new Color(0.32f, 0.55f, 0.24f, 1f), 48, 40);
        Sprite boulder = Resources.Load<Sprite>("World/Boulder");
        if (boulder == null) boulder = Block(new Color(0.55f, 0.56f, 0.58f, 1f), 40, 28);

        Fill(origin, tile, map, rng, taken, "Tree", tree, tile * 6.3f, "tree", 3.4f, 0.85f, 1.15f, 0.3125f);
        Fill(origin, tile, map, rng, taken, "Boulder", boulder, tile * 0.95f, "boulder", 5.4f, 1.05f, 0.85f, 1f);
        Fill(origin, tile, map, rng, taken, "Bush", bush, tile * 1.05f, "bush", 3.8f, 0.9f, 0.7f, 0.8f);
        Fill(origin, tile, map, rng, taken, "Stone", stone, tile * 0.42f, "stone", 3.1f, 0.8f, 0.45f, 0.72f);
        Sprite flint = Resources.Load<Sprite>("Items/Flint");
        if (flint == null) flint = stone;
        Fill(origin, tile, map, rng, taken, "Flint", flint, tile * 0.36f, "flint", 4.6f, 1f, 0.4f, 0.55f);
    }

    static Bounds MapBounds(Vector3 origin, float tile)
    {
        foreach (SpriteRenderer r in UnityEngine.Object.FindObjectsOfType<SpriteRenderer>())
        {
            if (r == null) continue;
            bool yard = r.gameObject.name == "Yard";
            bool named = r.sprite != null && r.sprite.name == "ground";
            if (yard || named) return r.bounds;
        }
        return new Bounds(origin, new Vector3(tile * 16f, tile * 16f, 0.1f));
    }

    void Fill(Vector3 origin, float tile, Bounds map, System.Random rng, List<Vector4> taken, string name, Sprite sprite, float height, string kind, float spacing, float jitter, float radius, float chance)
    {
        if (sprite == null) return;
        float clear = tile * 3.3f;
        float inset = tile * 1.15f;
        float step = Mathf.Max(tile, spacing * tile);
        float minX = map.min.x + inset;
        float maxX = map.max.x - inset;
        float minY = map.min.y + inset;
        float maxY = map.max.y - inset;
        if (maxX <= minX || maxY <= minY) return;
        for (float y = minY; y <= maxY + 0.01f; y += step)
        {
            for (float x = minX; x <= maxX + 0.01f; x += step)
            {
                if (rng.NextDouble() > chance) continue;
                float jx = ((float)rng.NextDouble() * 2f - 1f) * jitter * tile;
                float jy = ((float)rng.NextDouble() * 2f - 1f) * jitter * tile;
                var p = new Vector2(
                    Mathf.Clamp(x + jx, minX, maxX),
                    Mathf.Clamp(y + jy, minY, maxY));
                if (Vector2.Distance(p, origin) < clear) continue;
                float need = radius * tile;
                bool blocked = false;
                for (int i = 0; i < taken.Count; i++)
                {
                    var spot = taken[i];
                    if (Vector2.Distance(new Vector2(spot.x, spot.y), p) < spot.z + need)
                    {
                        blocked = true;
                        break;
                    }
                }
                if (blocked) continue;
                Vector2 tiles = (p - (Vector2)origin) / tile;
                SpriteRenderer sr = Place(name, origin, tiles, tile, sprite, height, kind);
                if (sr != null)
                {
                    if (kind == "tree")
                    {
                        trees.Add(sr);
                        spawnedTrees.Add(sr.GetComponent<YardTree>());
                    }
                    else if (kind == "bush") spawnedBushes.Add(sr.GetComponent<YardBush>());
                    else if (kind == "boulder") spawnedBoulders.Add(sr.GetComponent<YardBoulder>());
                    else if (kind == "stone" || kind == "flint") spawnedPickups.Add(sr.GetComponent<YardStone>());
                }
                taken.Add(new Vector4(p.x, p.y, need, 0f));
            }
        }
    }

    public void CaptureWorld(YardSave.Slot slot)
    {
        slot.trees.Clear();
        for (int i = 0; i < spawnedTrees.Count; i++)
        {
            YardTree tree = spawnedTrees[i];
            if (tree == null)
            {
                slot.trees.Add(new YardSave.TreeData { id = i, state = 2, fallLeft = false, logsLeft = 0 });
            }
            else if (tree.Down || tree.IsFalling)
            {
                slot.trees.Add(new YardSave.TreeData
                {
                    id = i,
                    state = 1,
                    fallLeft = tree.FallLeft,
                    logsLeft = Mathf.Max(1, tree.LogsLeft)
                });
            }
        }

        slot.brokenBushes.Clear();
        for (int i = 0; i < spawnedBushes.Count; i++)
            if (spawnedBushes[i] == null || spawnedBushes[i].IsBroken) slot.brokenBushes.Add(i);

        slot.brokenBoulders.Clear();
        for (int i = 0; i < spawnedBoulders.Count; i++)
            if (spawnedBoulders[i] == null || spawnedBoulders[i].IsBroken) slot.brokenBoulders.Add(i);

        slot.takenPickups.Clear();
        for (int i = 0; i < spawnedPickups.Count; i++)
            if (spawnedPickups[i] == null || spawnedPickups[i].IsTaken) slot.takenPickups.Add(i);
    }

    public void RestoreWorld(YardSave.Slot slot)
    {
        if (slot.trees != null)
        {
            for (int i = 0; i < slot.trees.Count; i++)
            {
                YardSave.TreeData data = slot.trees[i];
                if (data == null || data.id < 0 || data.id >= spawnedTrees.Count) continue;
                YardTree tree = spawnedTrees[data.id];
                if (tree == null) continue;
                if (data.state == 1) tree.RestoreFelled(data.fallLeft, data.logsLeft);
                else if (data.state == 2) tree.RestoreStumpOnly();
            }
        }

        if (slot.brokenBushes != null)
        {
            for (int i = 0; i < slot.brokenBushes.Count; i++)
            {
                int id = slot.brokenBushes[i];
                if (id < 0 || id >= spawnedBushes.Count) continue;
                if (spawnedBushes[id] != null) Destroy(spawnedBushes[id].gameObject);
            }
        }

        if (slot.brokenBoulders != null)
        {
            for (int i = 0; i < slot.brokenBoulders.Count; i++)
            {
                int id = slot.brokenBoulders[i];
                if (id < 0 || id >= spawnedBoulders.Count) continue;
                if (spawnedBoulders[id] != null) Destroy(spawnedBoulders[id].gameObject);
            }
        }

        if (slot.takenPickups != null)
        {
            for (int i = 0; i < slot.takenPickups.Count; i++)
            {
                int id = slot.takenPickups[i];
                if (id < 0 || id >= spawnedPickups.Count) continue;
                if (spawnedPickups[id] != null) Destroy(spawnedPickups[id].gameObject);
            }
        }
    }

    void LateUpdate()
    {
        if (player == null) player = UnityEngine.Object.FindObjectOfType<TopDownWalker>();
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        for (int i = 0; i < trees.Count; i++)
        {
            SpriteRenderer sr = trees[i];
            if (sr == null || sr.sprite == null) continue;
            sr.sortingOrder = YardFit.FootOrder(sr.bounds.min.y);
            YardTree felled = i < spawnedTrees.Count ? spawnedTrees[i] : sr.GetComponent<YardTree>();
            if (felled != null && felled.Down)
            {
                Color solid = sr.color;
                solid.a = 1f;
                sr.color = solid;
                continue;
            }
            float alpha = 1f;
            if (player != null)
            {
                Vector2 feet = player.Feet();
                float rise = feet.y - sr.bounds.min.y;
                float halfW = sr.bounds.extents.x;
                if (sr.sprite.rect.width >= 200f) halfW *= 148f / 256f;
                float height = sr.bounds.size.y;
                // Only while the feet are under the canopy. Standing south stays solid.
                if (rise > tile * 0.08f && rise < height && Mathf.Abs(feet.x - sr.bounds.center.x) < halfW)
                {
                    float nx = Mathf.Abs(feet.x - sr.bounds.center.x) / Mathf.Max(0.0001f, halfW);
                    float ny = rise / Mathf.Max(0.0001f, height);
                    float dist = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny));
                    alpha = Mathf.Lerp(0.32f, 1f, dist);
                }
            }
            Color tint = sr.color;
            tint.a = alpha;
            sr.color = tint;
        }
    }

    static SpriteRenderer Place(string name, Vector3 origin, Vector2 tiles, float tile, Sprite sprite, float height, string kind)
    {
        var go = new GameObject(name);
        go.transform.position = origin + new Vector3(tiles.x * tile, tiles.y * tile, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        float world = sprite.rect.height / Mathf.Max(1f, sprite.pixelsPerUnit);
        float s = height / Mathf.Max(0.0001f, world);
        go.transform.localScale = new Vector3(s, s, 1f);
        if (kind == "stone" || kind == "flint")
        {
            var pickup = go.AddComponent<YardStone>();
            pickup.itemId = kind == "flint" ? "flint" : "stone";
        }
        else if (kind == "bush") go.AddComponent<YardBush>();
        else if (kind == "boulder") go.AddComponent<YardBoulder>();
        else go.AddComponent<YardTree>();
        return sr;
    }

    static Sprite Block(Color color, int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        var pixels = new Color[w * h];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = color;
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0f), 64f);
    }

    static Sprite Circle(Color color, int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        var pixels = new Color[size * size];
        float r = size * 0.5f - 1f;
        Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
                pixels[y * size + x] = d <= r ? color : new Color(0f, 0f, 0f, 0f);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0f), 64f);
    }
}
