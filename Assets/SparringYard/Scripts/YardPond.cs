using UnityEngine;
using UnityEngine.SceneManagement;

// A small pond in the yard. Right-click the water when next to it to refill
// the water skins in the pack and hotbar. The player cannot walk into the water.
[DefaultExecutionOrder(130)]
public class YardPond : MonoBehaviour
{
    // Size of the water in tiles. Used for collision, refill distance, and clearing scatter.
    const float WidthTiles = 3.0f;
    const float HeightTiles = 1.65f;
    const int ShimmerFrames = 4;

    SpriteRenderer body;
    TopDownWalker player;
    YardPack cachedPack;
    YardChest cachedChest;

    void OnEnable()
    {
        YardSolids.Add(YardSolids.Ponds, this);
    }

    void OnDisable()
    {
        YardSolids.Remove(YardSolids.Ponds, this);
    }
    Sprite[] shimmer;
    float shimmerT;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Spawn()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (Object.FindObjectOfType<YardPond>() != null) return;
        if (YardSave.InMenu()) return;
        var go = new GameObject("Pond");
        go.AddComponent<SpriteRenderer>();
        go.AddComponent<YardPond>();
    }

    void Start()
    {
        body = GetComponent<SpriteRenderer>();
        player = Object.FindObjectOfType<TopDownWalker>();
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        // Always keep the starter pond in the origin chunk (0, 0), like the starter chest.
        Vector2 offset = YardTuning.Current.consumables.pondOffsetTiles;
        transform.position = new Vector3(offset.x * tile, offset.y * tile, 0f);

        // Draw the pond on the ground, under everything that stands on it.
        body.sortingOrder = -15;
        Sprite art = Resources.Load<Sprite>("World/Pond");
        if (art != null)
        {
            // The art is 64 PPU, so show it at its native size.
            body.sprite = art;
            transform.localScale = Vector3.one;
            // Each shimmer frame is a full pond image, so the animation swaps this sprite.
            var frames = new Sprite[ShimmerFrames];
            bool complete = true;
            for (int i = 0; i < ShimmerFrames; i++)
            {
                frames[i] = Resources.Load<Sprite>("World/PondShimmer/frame_" + i.ToString("000"));
                if (frames[i] == null) complete = false;
            }
            if (complete)
            {
                shimmer = frames;
                body.sprite = shimmer[0];
            }
        }
        else
        {
            // Fallback if the art is missing: the old pond drawn in code.
            body.sprite = PondSprite();
            float worldW = body.sprite.rect.width / body.sprite.pixelsPerUnit;
            float worldH = body.sprite.rect.height / body.sprite.pixelsPerUnit;
            transform.localScale = new Vector3(WidthTiles * tile / worldW, HeightTiles * tile / worldH, 1f);
        }

        ClearScatter();
    }

    // Remove scattered trees, bushes, rocks, and pickups that landed on or right beside the pond.
    void ClearScatter()
    {
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        foreach (SpriteRenderer sr in Object.FindObjectsOfType<SpriteRenderer>())
        {
            if (sr == null || sr == body) continue;
            bool scatter = sr.GetComponent<YardTree>() != null || sr.GetComponent<YardBush>() != null
                || sr.GetComponent<YardBoulder>() != null || sr.GetComponent<YardStone>() != null;
            if (!scatter) continue;
            Vector2 foot = new Vector2(sr.bounds.center.x, sr.bounds.min.y);
            if (EdgeDistance(foot) < tile * 0.6f) Destroy(sr.gameObject);
        }
    }

    void Update()
    {
        if (shimmer != null && body != null)
        {
            float step = Mathf.Max(0.01f, YardTuning.Current.consumables.pondShimmerSeconds);
            shimmerT = (shimmerT + Time.deltaTime) % (step * shimmer.Length);
            int frame = Mathf.Clamp(Mathf.FloorToInt(shimmerT / step), 0, shimmer.Length - 1);
            if (body.sprite != shimmer[frame]) body.sprite = shimmer[frame];
        }
    }

    bool Near()
    {
        if (player == null) player = Object.FindObjectOfType<TopDownWalker>();
        if (player == null) return false;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        float range = Mathf.Max(0.2f, YardTuning.Current.consumables.pondRefillRangeTiles) * tile;
        return EdgeDistance(player.Feet()) <= range;
    }

    bool ChestOpen()
    {
        if (cachedChest == null) cachedChest = Object.FindObjectOfType<YardChest>();
        return cachedChest != null && cachedChest.IsOpen;
    }

    // The pond under the cursor, if the cursor is on the water and the player is next to it.
    public static YardPond UnderCursor()
    {
        Camera cam = Camera.main;
        if (cam == null) return null;
        Vector3 world = cam.ScreenToWorldPoint(Input.mousePosition);
        Vector2 point = new Vector2(world.x, world.y);
        foreach (YardPond pond in YardSolids.Ponds)
        {
            if (pond == null || pond.body == null) continue;
            if (pond.EdgeDistance(point) <= 0f && pond.Near()) return pond;
        }
        return null;
    }

    // Same style as the bush menu: unavailable actions are hidden.
    public void OpenMenu()
    {
        if (!Near() || ChestOpen() || YardCamp.IsMoving || YardCamp.Opened() != null)
        {
            YardAct.Hide();
            return;
        }
        if (cachedPack == null) cachedPack = Object.FindObjectOfType<YardPack>();
        if (cachedPack == null || !cachedPack.HasRefillableWaterSkin())
        {
            YardAct.Hide();
            return;
        }
        var choices = new System.Collections.Generic.List<YardAct.Choice>();
        choices.Add(new YardAct.Choice { label = "Fill water skin", act = Fill });
        YardAct.Show(Input.mousePosition, choices);
    }

    void Fill()
    {
        if (this == null || !Near() || ChestOpen()) return;
        if (cachedPack == null) cachedPack = Object.FindObjectOfType<YardPack>();
        if (cachedPack != null) cachedPack.RefillWaterSkins();
    }

    // Deterministic keepout check so chunk scatter never spawns trees/rocks on top of the starter pond.
    public static bool KeepOut(Vector2 worldPos, float tile)
    {
        if (tile <= 0.0001f) return false;
        Vector2 offset = YardTuning.Current.consumables.pondOffsetTiles;
        Vector2 c = new Vector2(offset.x * tile, offset.y * tile);
        float rx = (WidthTiles * 0.5f + 0.6f) * tile;
        float ry = (HeightTiles * 0.5f + 0.6f) * tile;
        float dx = (worldPos.x - c.x) / rx;
        float dy = (worldPos.y - c.y) / ry;
        return dx * dx + dy * dy < 1f;
    }

    // Distance from a point to the pond's edge. 0 inside the water.
    public float EdgeDistance(Vector2 point)
    {
        Vector2 c = transform.position;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        float rx = WidthTiles * tile * 0.5f;
        float ry = HeightTiles * tile * 0.5f;
        // Scale the ellipse to a circle, measure, and scale back approximately.
        Vector2 d = new Vector2((point.x - c.x) / rx, (point.y - c.y) / ry);
        float m = d.magnitude;
        if (m <= 1f) return 0f;
        return (m - 1f) * Mathf.Min(rx, ry);
    }

    public bool Inside(Vector2 point, float margin)
    {
        Vector2 c = transform.position;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        float rx = WidthTiles * tile * 0.5f + margin;
        float ry = HeightTiles * tile * 0.5f + margin;
        Vector2 d = new Vector2((point.x - c.x) / rx, (point.y - c.y) / ry);
        return d.sqrMagnitude < 1f;
    }

    // Push a point that is inside the pond out to its edge.
    public Vector2 PushOut(Vector2 point, float margin)
    {
        Vector2 c = transform.position;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        float rx = WidthTiles * tile * 0.5f + margin;
        float ry = HeightTiles * tile * 0.5f + margin;
        Vector2 d = new Vector2((point.x - c.x) / rx, (point.y - c.y) / ry);
        float m = d.magnitude;
        if (m >= 1f) return point;
        if (m < 0.0001f) d = Vector2.down;
        else d /= m;
        return new Vector2(c.x + d.x * rx, c.y + d.y * ry);
    }

    static Sprite PondSprite()
    {
        const int w = 96;
        const int h = 66;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        var pixels = new Color[w * h];
        Color rim = new Color(0.36f, 0.30f, 0.18f, 1f);
        Color shallow = new Color(0.24f, 0.48f, 0.70f, 1f);
        Color deep = new Color(0.16f, 0.36f, 0.60f, 1f);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float nx = (x + 0.5f - w * 0.5f) / (w * 0.5f);
                float ny = (y + 0.5f - h * 0.5f) / (h * 0.5f);
                float m = nx * nx + ny * ny;
                Color c = new Color(0f, 0f, 0f, 0f);
                if (m <= 1f) c = m > 0.86f ? rim : m > 0.55f ? shallow : deep;
                pixels[y * w + x] = c;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 32f);
    }
}
