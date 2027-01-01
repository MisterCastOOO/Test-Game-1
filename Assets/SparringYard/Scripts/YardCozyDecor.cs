using System.Collections.Generic;
using UnityEngine;

// Decorative cozy overlays. No colliders; placement depends only on seed and chunk position.
public static partial class YardCozyArt
{
    public static Sprite EmptyIcon(string id)
    {
        if (!Enabled || id != "skin") return null;
        return Load("Items/waterskin_empty_icon");
    }

    static float DecorRoll(int seed, int x, int y, int salt)
    {
        return YardGrass.Variant(seed ^ salt, x, y, 10000) / 10000f;
    }

    static SpriteRenderer Decor(Transform parent, string path, float x, float y, float tile, int order)
    {
        Sprite sprite = Load(path);
        if (sprite == null) return null;
        var go = new GameObject("CozyDecor");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(Mathf.Round(x * 16f) / 16f * tile,
            Mathf.Round(y * 16f) / 16f * tile, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        return sr;
    }

    static void WaterDecorations(Transform chunkRoot, int seed, Vector2 centerTiles, float sizeTiles, float tile)
    {
        YardTuning t = YardTuning.Current;
        float shimmerDensity = Mathf.Clamp01(t.cozyWaterShimmerDensity);
        float shoreDensity = Mathf.Clamp01(t.cozyShoreDecorationDensity);
        if (shimmerDensity <= 0f && shoreDensity <= 0f) return;

        int size = Mathf.Max(1, Mathf.RoundToInt(sizeTiles));
        float originX = centerTiles.x - sizeTiles * 0.5f;
        float originY = centerTiles.y - sizeTiles * 0.5f;
        GameObject root = null;
        YardCozyWaterShimmer anim = null;

        for (int j = 0; j < size; j++)
        for (int i = 0; i < size; i++)
        {
            float x = originX + i;
            float y = originY + j;
            int gx = Mathf.RoundToInt(x);
            int gy = Mathf.RoundToInt(y);
            bool shimmer = DecorRoll(seed, gx, gy, 0x1b873593) < shimmerDensity;
            bool shore = DecorRoll(seed, gx, gy, 0x68e31da4) < shoreDensity;
            if (!shimmer && !shore) continue;
            if (YardWorldBounds.Enabled && !YardWorldBounds.IsInsideWorldTiles(x, y)) continue;

            int mask = 0;
            if (Wet(seed, x - 0.5f, y + 0.5f)) mask |= 8;
            if (Wet(seed, x + 0.5f, y + 0.5f)) mask |= 4;
            if (Wet(seed, x - 0.5f, y - 0.5f)) mask |= 2;
            if (Wet(seed, x + 0.5f, y - 0.5f)) mask |= 1;
            if (mask == 0) continue;

            if (root == null)
            {
                root = new GameObject("CozyWaterDecor");
                root.transform.SetParent(chunkRoot, false);
            }
            int pick = YardGrass.Variant(seed ^ 0x2c1b3c6d, gx, gy, 6);
            if (shimmer && mask == 15)
            {
                SpriteRenderer sr = Decor(root.transform, "Water/water_shimmer_01", x, y, tile, -17);
                if (sr != null)
                {
                    if (anim == null) anim = root.AddComponent<YardCozyWaterShimmer>();
                    anim.renderers.Add(sr);
                }
            }
            if (!shore) continue;
            bool nearEdge = mask != 15;
            if (!nearEdge)
            {
                nearEdge = !Wet(seed, x - 1.5f, y) || !Wet(seed, x + 1.5f, y) ||
                    !Wet(seed, x, y - 1.5f) || !Wet(seed, x, y + 1.5f);
            }
            if (!nearEdge) continue;

            if (pick < 3 && mask == 15)
            {
                Decor(root.transform, pick == 1 ? "Water/lilypad_02" : "Water/lilypad_01", x, y, tile, -16);
            }
            else
            {
                string[] reeds = { "Foliage/reeds_01", "Foliage/reeds_02", "Water/water_reeds" };
                Decor(root.transform, reeds[pick % 3], x, y - 0.15f, tile, YardFit.FootOrder((y - 0.15f) * tile));
            }
        }
    }

    public static void TreeDecorations(Transform chunkRoot, int seed, List<YardScatter.PlannedItem> plan, float tile)
    {
        if (!Enabled || chunkRoot == null || plan == null) return;
        float density = Mathf.Clamp01(YardTuning.Current.cozyTreeDecorationDensity);
        if (density <= 0f) return;
        float t = Mathf.Max(0.0001f, tile);
        GameObject root = new GameObject("CozyTreeDecor");
        root.transform.SetParent(chunkRoot, false);

        for (int i = 0; i < plan.Count; i++)
        {
            YardScatter.PlannedItem item = plan[i];
            if (item.kind != "tree" || YardScatter.InStartingTreeClearance(item.worldPos, tile)) continue;
            int gx = Mathf.RoundToInt(item.worldPos.x / t * 16f);
            int gy = Mathf.RoundToInt(item.worldPos.y / t * 16f);
            if (DecorRoll(seed, gx, gy, 0x3c6ef372) >= density) continue;
            int count = DecorRoll(seed, gx, gy, 0x4f1bbcdc) < 0.25f ? 2 : 1;
            for (int k = 0; k < count; k++)
            {
                float angle = DecorRoll(seed, gx, gy, 0x510e527f + k * 977) * Mathf.PI * 2f;
                float distance = 0.35f + DecorRoll(seed, gx, gy, 0x6a09e667 + k * 977) * 0.95f;
                float x = item.worldPos.x / t + Mathf.Cos(angle) * distance;
                float y = item.worldPos.y / t + Mathf.Sin(angle) * distance * 0.65f - (k == 0 ? 0.25f : 0f);
                if (YardWorldGen.At(seed, x, y).water >= 0.45f) continue;
                bool leaves = (DecorRoll(seed, gx, gy, 0x7f4a7c15) < 0.5f) != (k == 1);
                if (leaves) Decor(root.transform, "Foliage/leaf_pile", x, y, tile, -16);
                else Decor(root.transform, "Foliage/tall_grass", x, y, tile, YardFit.FootOrder(y * tile));
            }
        }
    }

    // All current cozy tree sprites have translucent shadow pixels at their base,
    // using the same two colors as Trees/shadow_tree_lg and shadow_tree_sm.
    // The sprites are imported without Read/Write enabled, so this records that check.
    static readonly Dictionary<Sprite, bool> bakedShadows = new Dictionary<Sprite, bool>();

    public static bool HasBakedTreeShadow(Sprite tree)
    {
        if (tree == null) return false;
        bool known;
        if (bakedShadows.TryGetValue(tree, out known)) return known;
        bool baked = false;
        Texture2D tex = tree.texture;
        if (tex != null && tex.isReadable)
        {
            Color32[] pixels = tex.GetPixels32();
            int width = tex.width;
            int x0 = Mathf.FloorToInt(tree.rect.x);
            int y0 = Mathf.FloorToInt(tree.rect.y);
            int w = Mathf.FloorToInt(tree.rect.width);
            int h = Mathf.Min(8, Mathf.FloorToInt(tree.rect.height));
            int count = 0;
            for (int y = y0; y < y0 + h && y < tex.height; y++)
            for (int x = x0; x < x0 + w && x < width; x++)
            {
                byte a = pixels[y * width + x].a;
                if (a > 0 && a < 255) count++;
            }
            baked = count >= 8;
        }
        else
        {
            string n = tree.name;
            baked = n == "tree_pine_lg" || n == "tree_pine_sm" || n == "tree_decid_green" ||
                n == "tree_decid_orange" || n == "tree_decid_red_gold";
        }
        bakedShadows[tree] = baked;
        return baked;
    }

    public static SpriteRenderer CreateTreeShadow(Transform parent, string treeArt, Sprite tree, Vector3 position)
    {
        if (!Enabled || tree == null || HasBakedTreeShadow(tree)) return null;
        Sprite shadow = Load(treeArt == "tree_pine_sm" ? "Trees/shadow_tree_sm" : "Trees/shadow_tree_lg");
        if (shadow == null) return null;
        var go = new GameObject("CozyTreeShadow");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = shadow;
        sr.sortingOrder = -16;
        return sr;
    }
}

public class YardCozyWaterShimmer : MonoBehaviour
{
    public readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
    int lastFrame = -2;

    void LateUpdate()
    {
        int frame = YardCozyArt.Enabled ? Mathf.FloorToInt(Time.time / 0.25f) % 3 : -1;
        if (frame == lastFrame) return;
        lastFrame = frame;
        Sprite s = frame >= 0 ? YardCozyArt.Load("Water/water_shimmer_0" + (frame + 1)) : null;
        for (int i = 0; i < renderers.Count; i++)
        {
            SpriteRenderer sr = renderers[i];
            if (sr == null) continue;
            sr.sprite = s;
            sr.enabled = s != null;
        }
    }
}
