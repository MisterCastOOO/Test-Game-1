using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Temporary workbench near the start, until craftable workbenches are added.
public class YardWorkbench : MonoBehaviour
{
    public bool isPlaced;
    static readonly List<YardWorkbench> benches = new List<YardWorkbench>();
    static Sprite cachedPlaceholder;

    // Starter workbench sits near spawn; crafted workbenches keep their placed position.
    public bool isStarter = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (Object.FindObjectOfType<YardWorkbench>() != null) return;
        if (YardSave.InMenu()) return;
        if (scene.name != YardSave.YardScene) return;
        new GameObject("Workbench").AddComponent<YardWorkbench>();
    }

    void OnEnable()
    {
        if (!benches.Contains(this)) benches.Add(this);
    }

    void OnDisable()
    {
        benches.Remove(this);
    }

    void Start()
    {
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        // Always keep the starter workbench in the origin chunk (0, 0), like the starter chest.
        if (isStarter && !isPlaced)
        {
            Vector2 offset = YardTuning.Current.durability.workbenchOffsetTiles;
            transform.position = new Vector3(offset.x * tile, offset.y * tile, 0f);
        }

        var graphic = new GameObject("Visual");
        graphic.transform.SetParent(transform, false);
        var body = graphic.AddComponent<SpriteRenderer>();
        Sprite art = Resources.Load<Sprite>("World/Workbench");
        body.sprite = art != null ? art : Placeholder();
        // Final art is 64 PPU and shown at its native scale.
        float scale = art != null ? 1f : tile;
        graphic.transform.localScale = new Vector3(scale, scale, 1f);
        // Sort by the workbench's base, like trees and bushes, so lower objects draw in front.
        body.sortingOrder = YardFit.FootOrder(body.bounds.min.y);
        YardCozyArt.AttachProp(graphic, "workbench");

        var label = new GameObject("Label");
        label.transform.SetParent(transform, false);
        label.transform.localPosition = new Vector3(0f, body.sprite.rect.height / body.sprite.pixelsPerUnit * scale + tile * YardTuning.Current.durability.workbenchLabelGap, 0f);
        var text = label.AddComponent<TextMesh>();
        text.text = "Workbench";
        text.anchor = TextAnchor.LowerCenter;
        text.alignment = TextAlignment.Center;
        text.characterSize = YardTuning.Current.durability.workbenchLabelSize;
        text.fontSize = YardTuning.Current.durability.workbenchLabelFontSize;
        text.color = new Color(0.96f, 0.94f, 0.88f, 1f);
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font != null) text.font = font;
        var rend = label.GetComponent<MeshRenderer>();
        if (rend != null) rend.sortingOrder = 8000;
    }

    public static bool PlayerNear()
    {
        return PlayerNear(YardTuning.Current.durability.workbenchRangeTiles);
    }

    public static bool PlayerNear(float rangeTiles)
    {
        if (benches.Count == 0) return false;
        TopDownWalker walker = Object.FindObjectOfType<TopDownWalker>();
        if (walker == null) return false;
        float range = Mathf.Max(0f, YardFit.TileWorld() * Mathf.Max(0f, rangeTiles));
        foreach (YardWorkbench bench in benches)
        {
            if (bench != null && Vector2.Distance(walker.Feet(), bench.transform.position) <= range)
                return true;
        }
        return false;
    }

    public static bool TryPlace(TopDownWalker walker)
    {
        if (walker == null) return false;
        Vector2 at;
        if (!YardCamp.CursorTile(out at)) return false;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        if (Vector2.Distance(walker.Feet(), at) > tile * YardTuning.Current.fire.placementRangeTiles) return false;
        if (YardChunks.Current != null && YardChunks.Current.IsDeepWater(at)) return false;
        foreach (YardWorkbench other in benches)
        {
            if (other != null && Vector2.Distance(other.transform.position, at) < tile * 0.75f) return false;
        }
        SpawnPlaced(at);
        return true;
    }

    public static YardWorkbench SpawnPlaced(Vector2 at)
    {
        var go = new GameObject("PlacedWorkbench");
        go.transform.position = new Vector3(at.x, at.y, 0f);
        var bench = go.AddComponent<YardWorkbench>();
        bench.isStarter = false;
        return bench;
    }

    public static List<YardSave.PlacedBenchData> CapturePlaced()
    {
        var list = new List<YardSave.PlacedBenchData>();
        foreach (YardWorkbench bench in benches)
        {
            if (bench == null || bench.isStarter) continue;
            list.Add(new YardSave.PlacedBenchData { x = bench.transform.position.x, y = bench.transform.position.y });
        }
        return list;
    }

    public static void RestorePlaced(List<YardSave.PlacedBenchData> items)
    {
        var existing = new List<YardWorkbench>(benches);
        foreach (YardWorkbench bench in existing)
        {
            if (bench != null && !bench.isStarter) Destroy(bench.gameObject);
        }
        if (items == null) return;
        for (int i = 0; i < items.Count; i++)
        {
            YardSave.PlacedBenchData d = items[i];
            if (d == null) continue;
            SpawnPlaced(new Vector2(d.x, d.y));
        }
    }

    public static Sprite PlaceholderSprite()
    {
        if (cachedPlaceholder == null) cachedPlaceholder = Placeholder();
        return cachedPlaceholder;
    }

    static Sprite Placeholder()
    {
        const int w = 96;
        const int h = 64;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[w * h];
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color dark = new Color(0.25f, 0.15f, 0.08f, 1f);
        Color wood = new Color(0.52f, 0.33f, 0.17f, 1f);
        Color top = new Color(0.68f, 0.47f, 0.26f, 1f);
        Color metal = new Color(0.48f, 0.49f, 0.51f, 1f);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = clear;
                bool leg = (x >= 8 && x <= 19) || (x >= 76 && x <= 87);
                if (leg && y < 38)
                    c = (x == 8 || x == 19 || x == 76 || x == 87 || y == 0) ? dark : wood;
                if (x >= 8 && x <= 87 && y >= 14 && y <= 21)
                    c = (y == 14 || y == 21) ? dark : wood;
                if (y >= 34 && y <= 51)
                {
                    if (x == 0 || x == w - 1 || y == 34 || y == 51 || y == 41) c = dark;
                    else c = y > 41 ? top : wood;
                }
                // A hammer lying on the table.
                if (x >= 26 && x <= 48 && y >= 45 && y <= 47) c = wood;
                if (x >= 22 && x <= 29 && y >= 42 && y <= 55) c = metal;
                pixels[y * w + x] = c;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0f), 64f);
    }
}
