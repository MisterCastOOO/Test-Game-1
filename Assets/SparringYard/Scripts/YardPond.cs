using UnityEngine;
using UnityEngine.SceneManagement;

// A small pond in the yard. Press E next to it to refill the water skins
// in the pack and hotbar. The player cannot walk into the water.
[DefaultExecutionOrder(130)]
public class YardPond : MonoBehaviour
{
    // Size of the water in tiles. Used for collision, refill distance, and clearing scatter.
    const float WidthTiles = 3.0f;
    const float HeightTiles = 1.65f;
    const int ShimmerFrames = 4;

    SpriteRenderer body;
    TextMesh prompt;
    MeshRenderer promptRend;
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
        Vector3 origin = player != null ? player.transform.position : Vector3.zero;
        Vector2 offset = YardTuning.Current.consumables.pondOffsetTiles;
        transform.position = origin + new Vector3(offset.x * tile, offset.y * tile, 0f);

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

        var label = new GameObject("Prompt");
        label.transform.SetParent(transform, false);
        float top = Mathf.Max(HeightTiles * tile * 0.5f, body.bounds.max.y - transform.position.y);
        label.transform.localPosition = new Vector3(0f, (top + 0.3f) / Mathf.Max(0.0001f, transform.localScale.y), 0f);
        // Counter the pond's own scale so the prompt keeps its normal size.
        label.transform.localScale = new Vector3(1f / transform.localScale.x, 1f / transform.localScale.y, 1f);
        prompt = label.AddComponent<TextMesh>();
        prompt.text = "E  Refill";
        prompt.anchor = TextAnchor.MiddleCenter;
        prompt.alignment = TextAlignment.Center;
        prompt.characterSize = 0.16f;
        prompt.fontSize = 32;
        prompt.color = new Color(0.96f, 0.94f, 0.88f, 1f);
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font != null) prompt.font = font;
        promptRend = prompt.GetComponent<MeshRenderer>();
        promptRend.sortingOrder = 8000;
        label.SetActive(false);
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
        if (player == null) player = Object.FindObjectOfType<TopDownWalker>();
        if (player == null || prompt == null) return;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        float range = Mathf.Max(0.2f, YardTuning.Current.consumables.pondRefillRangeTiles) * tile;
        if (cachedPack == null) cachedPack = Object.FindObjectOfType<YardPack>();
        YardPack pack = cachedPack;
        bool near = EdgeDistance(player.Feet()) <= range;
        bool show = near && pack != null && pack.HasWaterSkin() && !ChestClaims(tile);
        prompt.gameObject.SetActive(show);
        if (!show || !Input.GetKeyDown(KeyCode.E) || YardCamp.ClaimedE) return;
        pack.RefillWaterSkins();
    }

    bool ChestClaims(float tile)
    {
        if (cachedChest == null) cachedChest = Object.FindObjectOfType<YardChest>();
        YardChest chest = cachedChest;
        if (chest == null) return false;
        if (chest.IsOpen) return true;
        return player != null && Vector2.Distance(chest.transform.position, player.transform.position) <= tile * 1.25f;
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
