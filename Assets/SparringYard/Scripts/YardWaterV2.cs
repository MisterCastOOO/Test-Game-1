using UnityEngine;

// Per-chunk WaterV2 renderer for ponds, lakes, rivers, and the ocean border.
// Follows the WaterV2 chunk algorithm (Art/WaterV2/README.md):
// 32 px data grid (2x2 cells per 64 px world tile) with 64 px halo -> radius-1 Gaussian blur
// -> 8-level quantization -> bilinear interpolation + periodic noise -> threshold 0.5 ->
// signed distance mud banks + shallows + deep water + animated still/flow overlays.
public class YardWaterV2 : MonoBehaviour
{
    // Display pixels per 32-px data cell (8 => 16 px per 64-px world tile, 512x512 per 32-tile chunk).
    const int PxPerCell = 8;
    const float RefScale = 32f / PxPerCell; // 4.0 reference pixels per display pixel
    const int HaloCells = 2; // 64 px halo around chunk for bank, deep water, and flow continuity
    const float StillFrameSeconds = 0.20f;
    const float FlowFrameSeconds = 0.16f;

    static readonly Color32 ColWetLine   = new Color32(0x2E, 0x22, 0x19, 255); // #2e2219
    static readonly Color32 ColMudInner  = new Color32(0x4A, 0x35, 0x26, 255); // #4a3526
    static readonly Color32 ColMudMid    = new Color32(0x6B, 0x4C, 0x33, 255); // #6b4c33
    static readonly Color32 ColMudOuter  = new Color32(0x8F, 0x6A, 0x45, 255); // #8f6a45
    static readonly Color32 ColMudLight  = new Color32(0xB0, 0x8A, 0x5C, 255); // #b08a5c
    static readonly Color32 ColPebble    = new Color32(0x9A, 0x8E, 0x7A, 255);
    static readonly Color32 ColTuft      = new Color32(0x4D, 0x6E, 0x35, 255);
    static readonly Color32 ColWater     = new Color32(0x42, 0x6B, 0x72, 255); // #426b72
    static readonly Color32 ColShallows  = new Color32(0x6A, 0x92, 0x94, 255); // #6a9294
    static readonly Color32 ColDeep      = new Color32(0x2C, 0x4A, 0x55, 255); // #2c4a55

    static Texture2D[] stillTex;
    static Texture2D[,] flowTex;
    static bool overlaysLoaded;

    Texture2D baseTex;
    Sprite baseSprite;
    Texture2D[] animTex;
    Sprite[] animSprites;
    SpriteRenderer animRenderer;
    int lastFrame = -1;

    static void EnsureOverlays()
    {
        if (overlaysLoaded) return;
        overlaysLoaded = true;
        stillTex = new Texture2D[4];
        for (int f = 0; f < 4; f++)
            stillTex[f] = Resources.Load<Texture2D>("World/WaterV2/still/still_f" + f);
        flowTex = new Texture2D[8, 6];
        for (int d = 0; d < 8; d++)
            for (int f = 0; f < 6; f++)
                flowTex[d, f] = Resources.Load<Texture2D>("World/WaterV2/flow/flow_d" + d + "_f" + f);
    }

    public static YardWaterV2 BuildChunk(Transform parent, int seed, Vector2 centerTiles, float sizeTiles, float tile)
    {
        int cellsPerSide = Mathf.Max(2, Mathf.RoundToInt(sizeTiles) * 2); // 2 data cells per world tile
        int gridN = cellsPerSide + HaloCells * 2;
        float minTileX = centerTiles.x - sizeTiles * 0.5f;
        float minTileY = centerTiles.y - sizeTiles * 0.5f;

        // 1. Sample binary water mask over chunk + 64 px halo.
        float[] raw = new float[gridN * gridN];
        bool anyWater = false;
        for (int gy = 0; gy < gridN; gy++)
        {
            float wy = minTileY + (gy - HaloCells + 0.5f) * 0.5f;
            int row = gy * gridN;
            for (int gx = 0; gx < gridN; gx++)
            {
                float wx = minTileX + (gx - HaloCells + 0.5f) * 0.5f;
                bool w = YardWorldGen.At(seed, wx, wy).water >= 0.5f;
                if (w) { raw[row + gx] = 1f; anyWater = true; }
            }
        }
        if (!anyWater) return null;

        // 2. Gaussian blur radius 1.0 data cell (3x3) and quantize to 8 levels (0..7)/7.
        float[] q = new float[gridN * gridN];
        for (int gy = 0; gy < gridN; gy++)
        {
            int y0 = Mathf.Max(0, gy - 1);
            int y1 = gy;
            int y2 = Mathf.Min(gridN - 1, gy + 1);
            int row = gy * gridN;
            for (int gx = 0; gx < gridN; gx++)
            {
                int x0 = Mathf.Max(0, gx - 1);
                int x1 = gx;
                int x2 = Mathf.Min(gridN - 1, gx + 1);
                float b =
                    0.0751f * (raw[y0 * gridN + x0] + raw[y0 * gridN + x2] + raw[y2 * gridN + x0] + raw[y2 * gridN + x2]) +
                    0.1238f * (raw[y0 * gridN + x1] + raw[y1 * gridN + x0] + raw[y1 * gridN + x2] + raw[y2 * gridN + x1]) +
                    0.2042f * raw[y1 * gridN + x1];
                q[row + gx] = Mathf.RoundToInt(b * 7f) / 7f;
            }
        }

        // 3. Build display grid (chunk + 1-cell border for accurate local signed distance).
        int padPx = PxPerCell;
        int outSize = cellsPerSide * PxPerCell;
        int workSize = outSize + padPx * 2;
        bool[] isWater = new bool[workSize * workSize];
        float originRefX = minTileX * 64f;
        float originRefY = minTileY * 64f;

        for (int py = 0; py < workSize; py++)
        {
            float cy = (py - padPx + 0.5f) / PxPerCell + HaloCells - 0.5f;
            int iy = Mathf.Clamp(Mathf.FloorToInt(cy), 0, gridN - 2);
            float ty = Mathf.Clamp01(cy - iy);
            float refY = originRefY + (py - padPx + 0.5f) * RefScale;
            int row = py * workSize;
            for (int px = 0; px < workSize; px++)
            {
                float cx = (px - padPx + 0.5f) / PxPerCell + HaloCells - 0.5f;
                int ix = Mathf.Clamp(Mathf.FloorToInt(cx), 0, gridN - 2);
                float tx = Mathf.Clamp01(cx - ix);
                float b0 = q[iy * gridN + ix] + (q[iy * gridN + ix + 1] - q[iy * gridN + ix]) * tx;
                float b1 = q[(iy + 1) * gridN + ix] + (q[(iy + 1) * gridN + ix + 1] - q[(iy + 1) * gridN + ix]) * tx;
                float f0 = b0 + (b1 - b0) * ty;

                float refX = originRefX + (px - padPx + 0.5f) * RefScale;
                float n32 = PeriodicNoise(refX / 32f, refY / 32f, seed);
                float n16 = PeriodicNoise(refX / 16f, refY / 16f, seed ^ 0x51F3);
                float band = Mathf.Clamp01(1f - Mathf.Abs(f0 - 0.5f) / 0.48f);
                float f = f0 + 0.055f * (n32 + 0.35f * n16) * band;
                isWater[row + px] = f >= 0.5f;
            }
        }

        // 4. Signed Euclidean distance (approximate 2-pass Chamfer DT in reference pixels).
        float[] distInWater = ComputeDistanceToFalse(isWater, workSize, true);
        float[] distOnLand = ComputeDistanceToFalse(isWater, workSize, false);
        float[] sd = new float[workSize * workSize];
        for (int i = 0; i < sd.Length; i++)
            sd[i] = isWater[i] ? distInWater[i] * RefScale : -distOnLand[i] * RefScale;

        // 5. Paint base chunk texture (mud bank on land, shallows/water/deep in water).
        Color32[] pixels = new Color32[outSize * outSize];
        bool[] outWater = new bool[outSize * outSize];
        Color32 clear = new Color32(0, 0, 0, 0);

        for (int oy = 0; oy < outSize; oy++)
        {
            int wy = oy + padPx;
            float refY = originRefY + (oy + 0.5f) * RefScale;
            int outRow = oy * outSize;
            int wRow = wy * workSize;
            for (int ox = 0; ox < outSize; ox++)
            {
                int wx = ox + padPx;
                int wi = wRow + wx;
                float refX = originRefX + (ox + 0.5f) * RefScale;
                float d = sd[wi];

                if (isWater[wi])
                {
                    outWater[outRow + ox] = true;
                    if (d < 3.4f)
                    {
                        pixels[outRow + ox] = ColShallows;
                    }
                    else if (d > 12f)
                    {
                        // Blurred deep mask (water && sd > 20) + small noise
                        float deepAvg = SampleDeepBlur(sd, isWater, workSize, wx, wy);
                        float dn = 0.08f * PeriodicNoise(refX / 24f, refY / 24f, seed ^ 0x29A7);
                        pixels[outRow + ox] = (deepAvg + dn > 0.5f) ? ColDeep : ColWater;
                    }
                    else
                    {
                        pixels[outRow + ox] = ColWater;
                    }
                }
                else
                {
                    float landDist = -d;
                    float n3 = PeriodicNoise(refX / 28f, refY / 28f, seed ^ 0x13C1);
                    float n2 = PeriodicNoise(refX / 12f, refY / 12f, seed ^ 0x77B5);
                    float bankWidth = Mathf.Clamp(15f + 2f * n3 + 1.1f * n2, 11.5f, 18.5f);
                    if (landDist < bankWidth)
                    {
                        float t = landDist / bankWidth;
                        if (landDist < 2.2f) pixels[outRow + ox] = ColWetLine;
                        else if (t < 0.30f) pixels[outRow + ox] = ColMudInner;
                        else if (t < 0.58f) pixels[outRow + ox] = ColMudMid;
                        else if (t < 0.82f) pixels[outRow + ox] = ColMudOuter;
                        else
                        {
                            // Outer mud edge with scattered pebbles and grass tufts.
                            uint h = Hash2((int)Mathf.Floor(refX * 0.25f), (int)Mathf.Floor(refY * 0.25f), seed);
                            if ((h & 31u) == 0u) pixels[outRow + ox] = ColPebble;
                            else if ((h & 31u) == 1u) pixels[outRow + ox] = ColTuft;
                            else pixels[outRow + ox] = ColMudLight;
                        }
                    }
                    else
                    {
                        pixels[outRow + ox] = clear;
                    }
                }
            }
        }

        var go = new GameObject("WaterV2");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(centerTiles.x * tile, centerTiles.y * tile, 0f);
        var comp = go.AddComponent<YardWaterV2>();

        comp.baseTex = new Texture2D(outSize, outSize, TextureFormat.RGBA32, false);
        comp.baseTex.filterMode = FilterMode.Point;
        comp.baseTex.wrapMode = TextureWrapMode.Clamp;
        comp.baseTex.SetPixels32(pixels);
        comp.baseTex.Apply();
        float ppu = outSize / (sizeTiles * tile);
        comp.baseSprite = Sprite.Create(comp.baseTex, new Rect(0f, 0f, outSize, outSize), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = comp.baseSprite;
        sr.sortingOrder = -18;

        // 6. Pre-bake animated still shimmer overlay clipped to water pixels (4 frames @ 200 ms).
        EnsureOverlays();
        comp.BuildStillShimmer(outWater, outSize, ppu, originRefX, originRefY);
        return comp;
    }

    void BuildStillShimmer(bool[] outWater, int outSize, float ppu, float originRefX, float originRefY)
    {
        if (stillTex == null || stillTex[0] == null) return;
        animTex = new Texture2D[4];
        animSprites = new Sprite[4];
        Color32 clear = new Color32(0, 0, 0, 0);

        for (int f = 0; f < 4; f++)
        {
            Texture2D src = stillTex[f];
            if (src == null) continue;
            int sw = src.width;
            int sh = src.height;
            Color32[] srcPx = src.GetPixels32();
            Color32[] dstPx = new Color32[outSize * outSize];
            for (int oy = 0; oy < outSize; oy++)
            {
                int sy = ((Mathf.FloorToInt(originRefY + oy * RefScale) % sh) + sh) % sh;
                int outRow = oy * outSize;
                int sRow = sy * sw;
                for (int ox = 0; ox < outSize; ox++)
                {
                    if (!outWater[outRow + ox]) { dstPx[outRow + ox] = clear; continue; }
                    int sx = ((Mathf.FloorToInt(originRefX + ox * RefScale) % sw) + sw) % sw;
                    dstPx[outRow + ox] = srcPx[sRow + sx];
                }
            }
            Texture2D tex = new Texture2D(outSize, outSize, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(dstPx);
            tex.Apply();
            animTex[f] = tex;
            animSprites[f] = Sprite.Create(tex, new Rect(0f, 0f, outSize, outSize), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
        }

        var animGo = new GameObject("WaterV2Shimmer");
        animGo.transform.SetParent(transform, false);
        animGo.transform.localPosition = Vector3.zero;
        animRenderer = animGo.AddComponent<SpriteRenderer>();
        animRenderer.sortingOrder = -17;
        animRenderer.sprite = animSprites[0];
        lastFrame = 0;
    }

    void Update()
    {
        if (animRenderer == null || animSprites == null) return;
        int frame = Mathf.FloorToInt(Time.time / StillFrameSeconds) % animSprites.Length;
        if (frame != lastFrame && animSprites[frame] != null)
        {
            animRenderer.sprite = animSprites[frame];
            lastFrame = frame;
        }
    }

    void OnDestroy()
    {
        if (baseSprite != null) Destroy(baseSprite);
        if (baseTex != null) Destroy(baseTex);
        if (animSprites != null)
            for (int i = 0; i < animSprites.Length; i++)
                if (animSprites[i] != null) Destroy(animSprites[i]);
        if (animTex != null)
            for (int i = 0; i < animTex.Length; i++)
                if (animTex[i] != null) Destroy(animTex[i]);
    }

    static float SampleDeepBlur(float[] sd, bool[] isWater, int size, int x, int y)
    {
        float sum = 0f;
        int count = 0;
        for (int dy = -1; dy <= 1; dy++)
        {
            int ny = Mathf.Clamp(y + dy, 0, size - 1);
            int row = ny * size;
            for (int dx = -1; dx <= 1; dx++)
            {
                int nx = Mathf.Clamp(x + dx, 0, size - 1);
                int idx = row + nx;
                if (isWater[idx] && sd[idx] > 20f) sum += 1f;
                count++;
            }
        }
        return count > 0 ? sum / count : 0f;
    }

    // 2-pass Chamfer distance transform (1.0 orthogonal, 1.4142 diagonal).
    static float[] ComputeDistanceToFalse(bool[] mask, int n, bool targetValue)
    {
        float[] d = new float[n * n];
        const float inf = 1e5f;
        for (int i = 0; i < d.Length; i++)
            d[i] = (mask[i] == targetValue) ? inf : 0f;

        for (int y = 0; y < n; y++)
        {
            int row = y * n;
            for (int x = 0; x < n; x++)
            {
                int i = row + x;
                float best = d[i];
                if (best <= 0f) continue;
                if (x > 0) best = Mathf.Min(best, d[i - 1] + 1f);
                if (y > 0)
                {
                    best = Mathf.Min(best, d[i - n] + 1f);
                    if (x > 0) best = Mathf.Min(best, d[i - n - 1] + 1.4142f);
                    if (x < n - 1) best = Mathf.Min(best, d[i - n + 1] + 1.4142f);
                }
                d[i] = best;
            }
        }
        for (int y = n - 1; y >= 0; y--)
        {
            int row = y * n;
            for (int x = n - 1; x >= 0; x--)
            {
                int i = row + x;
                float best = d[i];
                if (best <= 0f) continue;
                if (x < n - 1) best = Mathf.Min(best, d[i + 1] + 1f);
                if (y < n - 1)
                {
                    best = Mathf.Min(best, d[i + n] + 1f);
                    if (x > 0) best = Mathf.Min(best, d[i + n - 1] + 1.4142f);
                    if (x < n - 1) best = Mathf.Min(best, d[i + n + 1] + 1.4142f);
                }
                d[i] = best;
            }
        }
        return d;
    }

    static float PeriodicNoise(float x, float y, int seed)
    {
        int x0 = Mathf.FloorToInt(x);
        int y0 = Mathf.FloorToInt(y);
        float fx = x - x0;
        float fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        float a = HashFloat(x0, y0, seed);
        float b = HashFloat(x0 + 1, y0, seed);
        float c = HashFloat(x0, y0 + 1, seed);
        float d = HashFloat(x0 + 1, y0 + 1, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy) * 2f - 1f;
    }

    static uint Hash2(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }
    }

    static float HashFloat(int x, int y, int seed)
    {
        return (Hash2(x, y, seed) & 0xFFFFu) / 65535f;
    }
}
