using System;
using System.Collections.Generic;
using UnityEngine;

// Restored deterministic world placement from 0dff374. All structures are placeholder shapes.
public static partial class YardWorldGen
{
    public const string LocTown = "Town";
    public const string LocCastle = "Castle";
    public const string LocBanditGround = "BanditGround";
    public const string LocWildArea = "WildArea";

    public class RoadPath
    {
        public readonly List<Vector2> points = new List<Vector2>();
        public float minX, maxX, minY, maxY;

        public void ComputeBounds()
        {
            if (points.Count == 0) return;
            minX = maxX = points[0].x;
            minY = maxY = points[0].y;
            for (int i = 1; i < points.Count; i++)
            {
                Vector2 p = points[i];
                if (p.x < minX) minX = p.x;
                if (p.x > maxX) maxX = p.x;
                if (p.y < minY) minY = p.y;
                if (p.y > maxY) maxY = p.y;
            }
        }
    }

    public class WorldPlan
    {
        public int inputSeed;
        public int effectiveSeed;
        public int attempts;
        public float halfWorldTiles;
        public float roadHalfWidth;
        public readonly List<YardSave.LocationData> locations = new List<YardSave.LocationData>();
        public readonly List<RoadPath> roads = new List<RoadPath>();

        public int worldChunks;
        public int chunkTiles;
        public YardTuning.PlacementGroup tuning;
        const int BucketTiles = 16;
        readonly Dictionary<long, List<RoadSegment>> buckets = new Dictionary<long, List<RoadSegment>>();
        struct RoadSegment { public Vector2 a, b; }
        float indexedRoadMargin;

        static long BucketKey(int x, int y) { return ((long)x << 32) ^ (uint)y; }

        public void BuildIndex()
        {
            buckets.Clear();
            indexedRoadMargin = roadHalfWidth + 4f;
            foreach (RoadPath road in roads)
            {
                for (int i = 0; i < road.points.Count - 1; i++)
                {
                    Vector2 a = road.points[i], b = road.points[i + 1];
                    int x0 = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - indexedRoadMargin) / BucketTiles);
                    int x1 = Mathf.FloorToInt((Mathf.Max(a.x, b.x) + indexedRoadMargin) / BucketTiles);
                    int y0 = Mathf.FloorToInt((Mathf.Min(a.y, b.y) - indexedRoadMargin) / BucketTiles);
                    int y1 = Mathf.FloorToInt((Mathf.Max(a.y, b.y) + indexedRoadMargin) / BucketTiles);
                    for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        long key = BucketKey(x, y);
                        List<RoadSegment> list;
                        if (!buckets.TryGetValue(key, out list)) { list = new List<RoadSegment>(); buckets[key] = list; }
                        list.Add(new RoadSegment { a = a, b = b });
                    }
                }
            }
        }

        public float RoadDistance(float tx, float ty, float extraMargin = 0f)
        {
            List<RoadSegment> list;
            if (!buckets.TryGetValue(BucketKey(Mathf.FloorToInt(tx / BucketTiles), Mathf.FloorToInt(ty / BucketTiles)), out list))
                return float.MaxValue;
            float best = float.MaxValue;
            for (int i = 0; i < list.Count; i++)
            {
                float d = DistSqToSegment(tx, ty, list[i].a, list[i].b);
                if (d < best) best = d;
            }
            return best == float.MaxValue ? best : Mathf.Sqrt(best);
        }

        public bool IsOnRoad(float tx, float ty, float extraMargin = 0f)
        {
            if (extraMargin <= 4f) return RoadDistance(tx, ty, extraMargin) <= roadHalfWidth + extraMargin;
            float maxD = roadHalfWidth + extraMargin;
            float maxDSq = maxD * maxD;
            for (int r = 0; r < roads.Count; r++)
            {
                RoadPath road = roads[r];
                if (tx < road.minX - maxD || tx > road.maxX + maxD || ty < road.minY - maxD || ty > road.maxY + maxD)
                    continue;
                List<Vector2> pts = road.points;
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    if (DistSqToSegment(tx, ty, pts[i], pts[i + 1]) <= maxDSq)
                        return true;
                }
            }
            return false;
        }

        public bool BlocksScatter(float tx, float ty, float itemRadiusTiles)
        {
            if (IsOnRoad(tx, ty, itemRadiusTiles + 0.65f)) return true;
            for (int i = 0; i < locations.Count; i++)
            {
                YardSave.LocationData loc = locations[i];
                if (loc.type == LocWildArea) continue;
                float r = loc.radius + itemRadiusTiles + 0.5f;
                float dx = tx - loc.x;
                float dy = ty - loc.y;
                if (dx * dx + dy * dy <= r * r) return true;
            }
            return false;
        }

        public void CopyLocationsTo(List<YardSave.LocationData> dest)
        {
            dest.Clear();
            for (int i = 0; i < locations.Count; i++)
            {
                YardSave.LocationData loc = locations[i];
                dest.Add(new YardSave.LocationData
                {
                    id = loc.id,
                    type = loc.type,
                    label = loc.label,
                    x = loc.x,
                    y = loc.y,
                    radius = loc.radius
                });
            }
        }
    }


    static YardTuning.PlacementGroup Placement
    {
        get { return YardTuning.Current.placement ?? fallbackPlacement; }
    }
    static readonly YardTuning.PlacementGroup fallbackPlacement = new YardTuning.PlacementGroup();
    static WorldPlan cachedPlan;
    static Sprite placeholderBlock;

    public static void ClearPlanCache() { cachedPlan = null; }

    public static WorldPlan GetPlan(int seed)
    {
        if (cachedPlan != null && cachedPlan.inputSeed == seed &&
            cachedPlan.worldChunks == YardWorldBounds.WorldSizeChunks &&
            cachedPlan.chunkTiles == YardWorldBounds.ChunkSizeTiles)
            return cachedPlan;
        cachedPlan = BuildPlan(seed);
        cachedPlan.locations.RemoveAll(loc => !PlacementInside(loc.x, loc.y, loc.radius));
        cachedPlan.worldChunks = YardWorldBounds.WorldSizeChunks;
        cachedPlan.chunkTiles = YardWorldBounds.ChunkSizeTiles;
        cachedPlan.tuning = Placement;
        cachedPlan.BuildIndex();
        return cachedPlan;
    }

    static WorldPlan BuildPlan(int inputSeed)
    {
        YardTuning.PlacementGroup p = Placement;
        float chunkTiles = YardWorldBounds.ChunkSizeTiles;
        // Use the nearer edge on both axes; the chunk grid is offset slightly from spawn.
        float halfWorld = Mathf.Min(-YardWorldBounds.LandMinTile, YardWorldBounds.LandMaxTile)
            - Mathf.Max(0f, p.edgeClearanceTiles);
        int maxAttempts = Mathf.Max(1, p.maxLayoutAttempts);
        WorldPlan bestFallback = null;

        // Keep the world's terrain and save seed unchanged. Only retry the placement layout.
        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            WorldPlan candidate;
            if (TryBuildAttempt(inputSeed, inputSeed, attempt + 1, chunkTiles, halfWorld, p, out candidate))
                return candidate;
            if (bestFallback == null || candidate.locations.Count > bestFallback.locations.Count)
                bestFallback = candidate;
        }

        if (bestFallback == null)
            bestFallback = new WorldPlan { inputSeed = inputSeed, effectiveSeed = inputSeed, attempts = maxAttempts,
                halfWorldTiles = halfWorld, roadHalfWidth = Mathf.Max(1f, p.roadWidthTiles * 0.5f) };

        // Connect any settlements left over by an unsuccessful attempt without crossing the world edge.
        if (bestFallback.roads.Count == 0)
        {
            var nodes = new List<Vector2> { Vector2.zero };
            foreach (YardSave.LocationData loc in bestFallback.locations)
                if (loc.type == LocTown || loc.type == LocCastle) nodes.Add(new Vector2(loc.x, loc.y));
            for (int i = 1; i < nodes.Count; i++)
            {
                Vector2 from = nodes[i - 1];
                Vector2 to = nodes[i];
                Vector2 dir = (to - from).normalized;
                var path = new RoadPath();
                path.points.Add(i == 1 ? from + dir * Mathf.Min(p.startRoadOffsetTiles, Vector2.Distance(from, to)) : from);
                path.points.Add(to);
                path.ComputeBounds();
                bestFallback.roads.Add(path);
            }
        }
        return bestFallback;
    }


    public static List<YardSave.LocationData> FindLocationsByType(int seed, string type)
    {
        WorldPlan plan = GetPlan(seed);
        var list = new List<YardSave.LocationData>();
        for (int i = 0; i < plan.locations.Count; i++)
        {
            if (string.IsNullOrEmpty(type) || plan.locations[i].type == type)
                list.Add(plan.locations[i]);
        }
        return list;
    }

    public static YardSave.LocationData FindNearestLocation(int seed, string type, Vector2 worldTiles, out float distTiles)
    {
        WorldPlan plan = GetPlan(seed);
        YardSave.LocationData best = null;
        float bestSq = float.MaxValue;
        for (int i = 0; i < plan.locations.Count; i++)
        {
            YardSave.LocationData loc = plan.locations[i];
            if (!string.IsNullOrEmpty(type) && loc.type != type) continue;
            float dx = loc.x - worldTiles.x;
            float dy = loc.y - worldTiles.y;
            float dSq = dx * dx + dy * dy;
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = loc;
            }
        }
        distTiles = best != null ? Mathf.Sqrt(bestSq) : float.MaxValue;
        return best;
    }

    public static List<YardSave.LocationData> FindLocationsWithin(int seed, string type, Vector2 worldTiles, float maxDistTiles)
    {
        WorldPlan plan = GetPlan(seed);
        var list = new List<YardSave.LocationData>();
        float maxSq = maxDistTiles * maxDistTiles;
        for (int i = 0; i < plan.locations.Count; i++)
        {
            YardSave.LocationData loc = plan.locations[i];
            if (!string.IsNullOrEmpty(type) && loc.type != type) continue;
            float dx = loc.x - worldTiles.x;
            float dy = loc.y - worldTiles.y;
            if (dx * dx + dy * dy <= maxSq) list.Add(loc);
        }
        return list;
    }


    static bool TryBuildAttempt(int inputSeed, int seed, int attemptNum, float chunkTiles, float halfWorld, YardTuning.PlacementGroup p, out WorldPlan plan)
    {
        float scale = YardWorldBounds.WorldSizeChunks / (float)Mathf.Max(1, p.referenceWorldSizeChunks);
        plan = new WorldPlan
        {
            inputSeed = inputSeed,
            effectiveSeed = seed,
            attempts = attemptNum,
            halfWorldTiles = halfWorld,
            roadHalfWidth = Mathf.Max(1f, p.roadWidthTiles * 0.5f)
        };

        var rng = new System.Random(unchecked((int)Mix((uint)inputSeed ^ Mix((uint)attemptNum * 0x9e3779b9u) ^ 0x42A17E3Du)));


        float wildFrac = Mathf.Clamp(p.wildOuterFraction, 0.1f, 0.45f);
        float innerMax = Mathf.Max(chunkTiles * 2f, halfWorld * (1f - wildFrac) - 12f);
        float townR = Mathf.Max(5f, p.townRadiusTiles);
        float castleR = Mathf.Max(5f, p.castleRadiusTiles);
        float banditR = Mathf.Max(5f, p.banditRadiusTiles);
        float wildR = Mathf.Max(5f, p.wildRadiusTiles);

        int minTowns = Mathf.Max(1, Mathf.RoundToInt(p.minTowns * scale));
        int maxTowns = Mathf.Max(minTowns, Mathf.RoundToInt(p.maxTowns * scale));
        int targetTowns = rng.Next(minTowns, maxTowns + 1);
        float minTownStart = Mathf.Max(1f, p.minTownFromStartChunks) * chunkTiles;
        float minTownSpace = Mathf.Max(1.5f, p.minTownSpacingChunks * scale) * chunkTiles;

        var towns = new List<YardSave.LocationData>();

        // 1. Place towns on dry, mostly open land inside the settled inner map.
        for (int ti = 0; ti < targetTowns; ti++)
        {
            bool firstTown = (ti == 0);
            float maxDist = firstTown ? Mathf.Min(innerMax, chunkTiles * p.firstTownMaxDistanceChunks) : innerMax;
            Vector2 bestPos = Vector2.zero;
            float bestScore = -999f;
            bool found = false;

            int samples = firstTown ? 90 : 120;
            for (int s = 0; s < samples; s++)
            {
                float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
                float dist = firstTown
                    ? minTownStart + (float)rng.NextDouble() * Mathf.Max(8f, maxDist - minTownStart)
                    : minTownStart + (float)Math.Sqrt(rng.NextDouble()) * Mathf.Max(8f, maxDist - minTownStart);
                float cx = Mathf.Cos(angle) * dist;
                float cy = Mathf.Sin(angle) * dist;
                if (Mathf.Abs(cx) > innerMax || Mathf.Abs(cy) > innerMax) continue;

                bool tooClose = false;
                for (int j = 0; j < towns.Count; j++)
                {
                    float dx = cx - towns[j].x;
                    float dy = cy - towns[j].y;
                    if (dx * dx + dy * dy < minTownSpace * minTownSpace) { tooClose = true; break; }
                }
                if (tooClose) continue;

                float openness;
                if (!IsDrySite(seed, cx, cy, townR, out openness)) continue;
                float score = openness + (firstTown ? (1f - dist / (maxDist + 1f)) * 0.25f : 0f);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestPos = new Vector2(cx, cy);
                    found = true;
                }
            }

            if (found)
            {
                var loc = new YardSave.LocationData
                {
                    id = "town_" + towns.Count,
                    type = LocTown,
                    label = "Town " + (towns.Count + 1),
                    x = Mathf.Round(bestPos.x),
                    y = Mathf.Round(bestPos.y),
                    radius = townR
                };
                towns.Add(loc);
                plan.locations.Add(loc);
            }
        }

        if (towns.Count < minTowns) return false;

        // 2. Place castle within maxCastleFromTownChunks of a town, on dry open land.
        float castleMaxDist = Mathf.Max(1f, p.maxCastleFromTownChunks) * chunkTiles;
        float castleMinDist = townR + castleR + 8f;
        YardSave.LocationData castle = null;
        for (int ti = 0; ti < towns.Count && castle == null; ti++)
        {
            YardSave.LocationData host = towns[ti];
            Vector2 bestPos = Vector2.zero;
            float bestScore = -999f;
            bool found = false;

            for (int s = 0; s < 100; s++)
            {
                float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
                float dist = castleMinDist + (float)rng.NextDouble() * Mathf.Max(4f, castleMaxDist - castleMinDist);
                float cx = host.x + Mathf.Cos(angle) * dist;
                float cy = host.y + Mathf.Sin(angle) * dist;
                if (Mathf.Abs(cx) > innerMax + 12f || Mathf.Abs(cy) > innerMax + 12f) continue;
                if (cx * cx + cy * cy < (castleR + 12f) * (castleR + 12f)) continue;

                bool overlapsTown = false;
                for (int j = 0; j < towns.Count; j++)
                {
                    float dx = cx - towns[j].x;
                    float dy = cy - towns[j].y;
                    float minD = townR + castleR + 6f;
                    if (dx * dx + dy * dy < minD * minD) { overlapsTown = true; break; }
                }
                if (overlapsTown) continue;

                float openness;
                if (!IsDrySite(seed, cx, cy, castleR, out openness)) continue;
                if (openness > bestScore)
                {
                    bestScore = openness;
                    bestPos = new Vector2(cx, cy);
                    found = true;
                }
            }

            if (found)
            {
                castle = new YardSave.LocationData
                {
                    id = "castle_0",
                    type = LocCastle,
                    label = "Castle",
                    x = Mathf.Round(bestPos.x),
                    y = Mathf.Round(bestPos.y),
                    radius = castleR
                };
                plan.locations.Add(castle);
            }
        }

        if (castle == null) return false;

        // 3. Place bandit grounds at least minBanditFromTownChunks from any town.
        int banditTarget = Mathf.Max(1, Mathf.RoundToInt(p.banditGroundCount * scale));
        float minBanditTown = Mathf.Max(1.5f, p.minBanditFromTownChunks * scale) * chunkTiles;
        float banditLimit = halfWorld - banditR - 10f;
        var bandits = new List<YardSave.LocationData>();

        for (int bi = 0; bi < banditTarget; bi++)
        {
            Vector2 bestPos = Vector2.zero;
            float bestScore = -999f;
            bool found = false;

            for (int s = 0; s < 140; s++)
            {
                float cx = ((float)rng.NextDouble() * 2f - 1f) * banditLimit;
                float cy = ((float)rng.NextDouble() * 2f - 1f) * banditLimit;
                if (cx * cx + cy * cy < (chunkTiles * 2f) * (chunkTiles * 2f)) continue;

                bool blocked = false;
                for (int j = 0; j < towns.Count; j++)
                {
                    float dx = cx - towns[j].x;
                    float dy = cy - towns[j].y;
                    if (dx * dx + dy * dy < minBanditTown * minBanditTown) { blocked = true; break; }
                }
                if (blocked) continue;
                {
                    float dx = cx - castle.x;
                    float dy = cy - castle.y;
                    if (dx * dx + dy * dy < (chunkTiles * 2f) * (chunkTiles * 2f)) continue;
                }
                for (int j = 0; j < bandits.Count; j++)
                {
                    float dx = cx - bandits[j].x;
                    float dy = cy - bandits[j].y;
                    if (dx * dx + dy * dy < (chunkTiles * 3f) * (chunkTiles * 3f)) { blocked = true; break; }
                }
                if (blocked) continue;

                float openness;
                if (!IsDrySite(seed, cx, cy, banditR, out openness)) continue;
                // Bandits prefer woods and hills over open plains.
                Sample mid = At(seed, cx, cy);
                float score = mid.deep * 1.4f + mid.hills * 1.2f + mid.forest * 1.0f + mid.plains * 0.4f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestPos = new Vector2(cx, cy);
                    found = true;
                }
            }

            if (found)
            {
                var loc = new YardSave.LocationData
                {
                    id = "bandit_" + bandits.Count,
                    type = LocBanditGround,
                    label = "Bandit Ground " + (bandits.Count + 1),
                    x = Mathf.Round(bestPos.x),
                    y = Mathf.Round(bestPos.y),
                    radius = banditR
                };
                bandits.Add(loc);
                plan.locations.Add(loc);
            }
        }

        if (bandits.Count < 1) return false;

        // 4. Place wild areas in the outer quarter of the map (one per quadrant when >= 4).
        int wildTarget = Mathf.Max(1, Mathf.RoundToInt(p.wildAreaCount * scale));
        float wildInner = halfWorld * (1f - wildFrac);
        float wildOuter = halfWorld - wildR - 8f;
        string[] quadNames = { "NE", "NW", "SW", "SE" };
        float[] qx = { 1f, -1f, -1f, 1f };
        float[] qy = { 1f, 1f, -1f, -1f };
        int wildPlaced = 0;

        for (int wi = 0; wi < wildTarget; wi++)
        {
            int q = wi % 4;
            Vector2 bestPos = Vector2.zero;
            float bestScore = -999f;
            bool found = false;

            for (int s = 0; s < 80; s++)
            {
                float cx = qx[q] * ((float)rng.NextDouble() * wildOuter);
                float cy = qy[q] * ((float)rng.NextDouble() * wildOuter);
                if (Mathf.Max(Mathf.Abs(cx), Mathf.Abs(cy)) < wildInner)
                {
                    if (rng.NextDouble() < 0.5) cx = qx[q] * (wildInner + (float)rng.NextDouble() * Mathf.Max(4f, wildOuter - wildInner));
                    else cy = qy[q] * (wildInner + (float)rng.NextDouble() * Mathf.Max(4f, wildOuter - wildInner));
                }

                bool blocked = false;
                for (int j = 0; j < plan.locations.Count; j++)
                {
                    YardSave.LocationData other = plan.locations[j];
                    float dx = cx - other.x;
                    float dy = cy - other.y;
                    float minD = wildR + other.radius + 16f;
                    if (dx * dx + dy * dy < minD * minD) { blocked = true; break; }
                }
                if (blocked) continue;

                float openness;
                if (!IsDrySite(seed, cx, cy, wildR * 0.7f, out openness)) continue;
                Sample mid = At(seed, cx, cy);
                float score = mid.deep * 1.5f + mid.hills * 1.2f + mid.forest * 1.0f + mid.plains * 0.7f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestPos = new Vector2(cx, cy);
                    found = true;
                }
            }

            if (found)
            {
                plan.locations.Add(new YardSave.LocationData
                {
                    id = "wild_" + wildPlaced,
                    type = LocWildArea,
                    label = "Wild Area (" + quadNames[q] + ")",
                    x = Mathf.Round(bestPos.x),
                    y = Mathf.Round(bestPos.y),
                    radius = wildR
                });
                wildPlaced++;
            }
        }

        if (wildPlaced < 1) return false;

        // 5. Lay walkable roads linking settlements + starting clearing via deterministic A*.
        var roadNodes = new List<Vector2>();
        roadNodes.Add(Vector2.zero); // Start clearing links to the nearest settlement.
        for (int i = 0; i < towns.Count; i++) roadNodes.Add(new Vector2(towns[i].x, towns[i].y));
        roadNodes.Add(new Vector2(castle.x, castle.y));

        if (!BuildRoadNetwork(seed, halfWorld, roadNodes, plan.roads))
            return false;

        return true;
    }

    static bool PlacementInside(float x, float y, float radius)
    {
        float r = Mathf.Max(0f, radius) + Mathf.Max(0f, Placement.edgeClearanceTiles);
        return x - r >= YardWorldBounds.LandMinTile && y - r >= YardWorldBounds.LandMinTile &&
               x + r < YardWorldBounds.LandMaxTile && y + r < YardWorldBounds.LandMaxTile;
    }

    static bool IsDrySite(int seed, float cx, float cy, float radius, out float openness)
    {
        openness = 0f;
        if (!PlacementInside(cx, cy, radius + 1f)) return false;
        Sample c = At(seed, cx, cy);
        if (c.water > 0.05f || c.shore > 0.35f) return false;
        openness += c.plains * 1.4f + c.forest * 1.0f + c.hills * 0.35f + c.deep * 0.2f;
        int count = 1;

        for (int ring = 1; ring <= 2; ring++)
        {
            float r = radius * (ring == 1 ? 0.55f : 1.0f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                Sample s = At(seed, cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
                if (s.water > 0.05f || s.shore > 0.35f) return false;
                openness += s.plains * 1.4f + s.forest * 1.0f + s.hills * 0.35f + s.deep * 0.2f;
                count++;
            }
        }
        openness /= count;
        return true;
    }

    // -------------------------------------------------------------------------
    // Deterministic A* Road Router (coarse 4-tile grid across the finite map)
    // -------------------------------------------------------------------------

    static bool BuildRoadNetwork(int seed, float halfWorld, List<Vector2> nodes, List<RoadPath> outRoads)
    {
        if (nodes.Count < 2) return true;

        // Prim's Minimum Spanning Tree over nodes so every settlement & start is connected.
        int n = nodes.Count;
        var inTree = new bool[n];
        inTree[0] = true;
        var edges = new List<KeyValuePair<int, int>>(n - 1);

        for (int step = 0; step < n - 1; step++)
        {
            int bestA = -1, bestB = -1;
            float bestD = float.MaxValue;
            for (int a = 0; a < n; a++)
            {
                if (!inTree[a]) continue;
                for (int b = 0; b < n; b++)
                {
                    if (inTree[b]) continue;
                    float dx = nodes[a].x - nodes[b].x;
                    float dy = nodes[a].y - nodes[b].y;
                    float d = dx * dx + dy * dy;
                    if (d < bestD)
                    {
                        bestD = d;
                        bestA = a;
                        bestB = b;
                    }
                }
            }
            if (bestA < 0 || bestB < 0) break;
            inTree[bestB] = true;
            edges.Add(new KeyValuePair<int, int>(bestA, bestB));
        }

        float gridStep = Mathf.Max(2f, Placement.roadGridStepTiles *
            YardWorldBounds.WorldSizeChunks / (float)Mathf.Max(1, Placement.referenceWorldSizeChunks));
        float origin = YardWorldBounds.LandMinTile;
        int gridN = Mathf.Max(32, Mathf.CeilToInt(YardWorldBounds.WorldSizeTiles / gridStep) + 1);
        var cellCost = new float[gridN * gridN]; // 0 = uncomputed
        var isRoadCell = new bool[gridN * gridN];

        for (int e = 0; e < edges.Count; e++)
        {
            Vector2 from = nodes[edges[e].Key];
            Vector2 to = nodes[edges[e].Value];

            // Start road just outside the starting clearing so it doesn't cross chest/dummy.
            Vector2 startPt = from;
            if (edges[e].Key == 0)
            {
                Vector2 dir = (to - from).normalized;
                startPt = from + dir * Placement.startRoadOffsetTiles;
            }

            RoadPath path = RouteRoadAStar(seed, gridN, gridStep, origin, cellCost, isRoadCell, startPt, to);
            if (path == null || path.points.Count < 2) return false;
            outRoads.Add(path);
        }
        return true;
    }

    static float CellTerrainCost(int seed, int gx, int gy, int gridN, float gridStep, float origin, float[] cache, bool[] roadCells)
    {
        int idx = gy * gridN + gx;
        if (roadCells[idx]) return 0.65f;
        float c = cache[idx];
        if (c > 0f) return c;
        float wx = origin + gx * gridStep;
        float wy = origin + gy * gridStep;
        if (!PlacementInside(wx, wy, Mathf.Max(1f, Placement.roadWidthTiles * 0.5f)))
        {
            cache[idx] = 100000f;
            return cache[idx];
        }
        Sample s = At(seed, wx, wy);
        if (s.water >= 0.75f) c = 6.5f;
        else if (s.water >= 0.35f) c = 4.2f;
        else if (s.shore > 0.3f) c = 1.45f;
        else c = 1f + s.hills * 0.25f + s.deep * 0.25f;
        cache[idx] = c;
        return c;
    }

    static RoadPath RouteRoadAStar(int seed, int gridN, float gridStep, float origin, float[] costCache, bool[] roadCells, Vector2 start, Vector2 goal)
    {
        int sx = Mathf.Clamp(Mathf.RoundToInt((start.x - origin) / gridStep), 1, gridN - 2);
        int sy = Mathf.Clamp(Mathf.RoundToInt((start.y - origin) / gridStep), 1, gridN - 2);
        int gx = Mathf.Clamp(Mathf.RoundToInt((goal.x - origin) / gridStep), 1, gridN - 2);
        int gy = Mathf.Clamp(Mathf.RoundToInt((goal.y - origin) / gridStep), 1, gridN - 2);

        int total = gridN * gridN;
        int startIdx = sy * gridN + sx;
        int goalIdx = gy * gridN + gx;

        var gScore = new float[total];
        var cameFrom = new int[total];
        var closed = new bool[total];
        for (int i = 0; i < total; i++) { gScore[i] = float.MaxValue; cameFrom[i] = -1; }

        // Simple binary min-heap for deterministic fast A*.
        var heapIdx = new List<int>(512);
        var heapF = new List<float>(512);
        gScore[startIdx] = 0f;
        HeapPush(heapIdx, heapF, startIdx, Octile(sx, sy, gx, gy));

        int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        int[] dy = { 0, 0, 1, -1, 1, -1, 1, -1 };
        float[] dStep = { 1f, 1f, 1f, 1f, 1.4142f, 1.4142f, 1.4142f, 1.4142f };

        int expanded = 0;
        bool reached = false;
        while (heapIdx.Count > 0 && expanded < Placement.maxRoadSearchSteps)
        {
            int cur = HeapPop(heapIdx, heapF);
            if (closed[cur]) continue;
            closed[cur] = true;
            expanded++;
            if (cur == goalIdx) { reached = true; break; }

            int cx = cur % gridN;
            int cy = cur / gridN;
            float cg = gScore[cur];

            for (int d = 0; d < 8; d++)
            {
                int nx = cx + dx[d];
                int ny = cy + dy[d];
                if (nx < 1 || ny < 1 || nx >= gridN - 1 || ny >= gridN - 1) continue;
                int nIdx = ny * gridN + nx;
                if (closed[nIdx]) continue;
                if (!PlacementInside(origin + nx * gridStep, origin + ny * gridStep, Mathf.Max(1f, Placement.roadWidthTiles * 0.5f))) continue;
                float moveCost = CellTerrainCost(seed, nx, ny, gridN, gridStep, origin, costCache, roadCells) * dStep[d];
                float ng = cg + moveCost;
                if (ng < gScore[nIdx])
                {
                    gScore[nIdx] = ng;
                    cameFrom[nIdx] = cur;
                    HeapPush(heapIdx, heapF, nIdx, ng + Octile(nx, ny, gx, gy));
                }
            }
        }

        if (!reached) return null;

        var raw = new List<Vector2>();
        int trace = goalIdx;
        while (trace >= 0)
        {
            roadCells[trace] = true;
            int tx = trace % gridN;
            int ty = trace / gridN;
            raw.Add(new Vector2(origin + tx * gridStep, origin + ty * gridStep));
            if (trace == startIdx) break;
            trace = cameFrom[trace];
        }
        raw.Reverse();
        raw[0] = start;
        raw[raw.Count - 1] = goal;

        // One pass of gentle Chaikin-style corner smoothing so roads feel organic.
        var path = new RoadPath();
        path.points.Add(raw[0]);
        for (int i = 1; i < raw.Count - 1; i++)
        {
            Vector2 p = raw[i - 1] * 0.2f + raw[i] * 0.6f + raw[i + 1] * 0.2f;
            path.points.Add(p);
        }
        path.points.Add(raw[raw.Count - 1]);
        path.ComputeBounds();
        return path;
    }

    static float Octile(int ax, int ay, int bx, int by)
    {
        int dx = Mathf.Abs(ax - bx);
        int dy = Mathf.Abs(ay - by);
        return Mathf.Max(dx, dy) + 0.4142f * Mathf.Min(dx, dy);
    }

    static void HeapPush(List<int> idx, List<float> f, int node, float priority)
    {
        idx.Add(node);
        f.Add(priority);
        int i = idx.Count - 1;
        while (i > 0)
        {
            int p = (i - 1) >> 1;
            if (f[p] <= f[i]) break;
            int ti = idx[p]; idx[p] = idx[i]; idx[i] = ti;
            float tf = f[p]; f[p] = f[i]; f[i] = tf;
            i = p;
        }
    }

    static int HeapPop(List<int> idx, List<float> f)
    {
        int root = idx[0];
        int last = idx.Count - 1;
        idx[0] = idx[last];
        f[0] = f[last];
        idx.RemoveAt(last);
        f.RemoveAt(last);
        int i = 0;
        int count = idx.Count;
        while (true)
        {
            int l = (i << 1) + 1;
            int r = l + 1;
            int smallest = i;
            if (l < count && f[l] < f[smallest]) smallest = l;
            if (r < count && f[r] < f[smallest]) smallest = r;
            if (smallest == i) break;
            int ti = idx[smallest]; idx[smallest] = idx[i]; idx[i] = ti;
            float tf = f[smallest]; f[smallest] = f[i]; f[i] = tf;
            i = smallest;
        }
        return root;
    }

    static float DistSqToSegment(float px, float py, Vector2 a, Vector2 b)
    {
        float abx = b.x - a.x;
        float aby = b.y - a.y;
        float lenSq = abx * abx + aby * aby;
        if (lenSq < 0.0001f)
        {
            float dx0 = px - a.x;
            float dy0 = py - a.y;
            return dx0 * dx0 + dy0 * dy0;
        }
        float t = Mathf.Clamp01(((px - a.x) * abx + (py - a.y) * aby) / lenSq);
        float cx = a.x + abx * t;
        float cy = a.y + aby * t;
        float dx = px - cx;
        float dy = py - cy;
        return dx * dx + dy * dy;
    }

    // -------------------------------------------------------------------------
    // Ground Overlay Rendering (Biomes + Roads + Bridges + Settlement Pads)
    // -------------------------------------------------------------------------


    static Sprite PlaceholderBlock()
    {
        if (placeholderBlock != null) return placeholderBlock;
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        var pixels = new Color[16];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
        tex.SetPixels(pixels);
        tex.Apply();
        placeholderBlock = Sprite.Create(tex, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f, 0, SpriteMeshType.FullRect);
        return placeholderBlock;
    }

    public static void SpawnLocationPlaceholder(YardSave.LocationData loc, Transform chunkRoot, float tile)
    {
        if (!YardTuning.ForestOnly.worldPlacement || loc == null || chunkRoot == null) return;
        var root = new GameObject("Location_" + loc.id);
        root.transform.SetParent(chunkRoot, false);
        root.transform.position = new Vector3(loc.x * tile, loc.y * tile, 0f);

        // Generated towns draw their own pieces (YardGeneratedTowns).
        if (loc.type == LocTown && YardTuning.ForestOnly.generatedTowns && YardGeneratedTowns.T.enabled && YardGeneratedTowns.T.replaceTownPlaceholders) return;

        if (loc.type == LocTown)
        {
            Color wall = new Color(0.70f, 0.54f, 0.36f, 1f);
            Color roof = new Color(0.56f, 0.25f, 0.18f, 1f);
            AddBox(root.transform, new Vector2(-4.2f, 3.2f) * tile, new Vector2(3.2f, 2.2f) * tile, wall, -17);
            AddBox(root.transform, new Vector2(-4.2f, 3.6f) * tile, new Vector2(3.5f, 1.1f) * tile, roof, -16);
            AddBox(root.transform, new Vector2(4.2f, 3.0f) * tile, new Vector2(3.4f, 2.2f) * tile, wall, -17);
            AddBox(root.transform, new Vector2(4.2f, 3.4f) * tile, new Vector2(3.7f, 1.1f) * tile, roof, -16);
            AddBox(root.transform, new Vector2(-4.0f, -3.6f) * tile, new Vector2(2.8f, 2.0f) * tile, wall, -17);
            AddBox(root.transform, new Vector2(-4.0f, -3.2f) * tile, new Vector2(3.1f, 1.0f) * tile, roof, -16);
            AddBox(root.transform, new Vector2(4.0f, -3.4f) * tile, new Vector2(3.0f, 2.0f) * tile, wall, -17);
            AddBox(root.transform, new Vector2(4.0f, -3.0f) * tile, new Vector2(3.3f, 1.0f) * tile, roof, -16);
        }
        else if (loc.type == LocCastle)
        {
            Color stone = new Color(0.45f, 0.46f, 0.50f, 1f);
            Color tower = new Color(0.32f, 0.34f, 0.38f, 1f);
            AddBox(root.transform, new Vector2(0f, 2.5f) * tile, new Vector2(6.5f, 4.0f) * tile, stone, -17);
            AddBox(root.transform, new Vector2(-4.0f, 4.5f) * tile, new Vector2(2.0f, 2.0f) * tile, tower, -16);
            AddBox(root.transform, new Vector2(4.0f, 4.5f) * tile, new Vector2(2.0f, 2.0f) * tile, tower, -16);
            AddBox(root.transform, new Vector2(-4.0f, -3.5f) * tile, new Vector2(2.0f, 2.0f) * tile, tower, -16);
            AddBox(root.transform, new Vector2(4.0f, -3.5f) * tile, new Vector2(2.0f, 2.0f) * tile, tower, -16);
        }
        else if (loc.type == LocBanditGround)
        {
            Color tent = new Color(0.48f, 0.20f, 0.16f, 1f);
            Color pit = new Color(0.22f, 0.19f, 0.17f, 1f);
            AddBox(root.transform, Vector2.zero, new Vector2(1.4f, 1.4f) * tile, pit, -17);
            AddBox(root.transform, new Vector2(-3.2f, 2.2f) * tile, new Vector2(2.2f, 1.5f) * tile, tent, -16);
            AddBox(root.transform, new Vector2(3.4f, 1.8f) * tile, new Vector2(2.2f, 1.5f) * tile, tent, -16);
            AddBox(root.transform, new Vector2(0.4f, -3.2f) * tile, new Vector2(2.4f, 1.5f) * tile, tent, -16);
        }
        else
        {
            Color cairn = new Color(0.50f, 0.56f, 0.44f, 1f);
            AddBox(root.transform, Vector2.zero, new Vector2(1.2f, 1.2f) * tile, cairn, -17);
        }

        // Floating placeholder label so each placed area is easy to spot while testing.
        var labelGo = new GameObject("Sign");
        labelGo.transform.SetParent(root.transform, false);
        labelGo.transform.localPosition = new Vector3(0f, 0.9f * tile, 0f);
        var tm = labelGo.AddComponent<TextMesh>();
        tm.text = loc.label;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.characterSize = Placement.signCharacterSize * tile;
        tm.fontSize = 36;
        tm.color = new Color(0.98f, 0.95f, 0.85f, 1f);
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font != null) tm.font = font;
        MeshRenderer mr = tm.GetComponent<MeshRenderer>();
        if (mr != null) mr.sortingOrder = 7900;
    }


    static Color PlacementBlend(Color dst, Color src, float weight)
    {
        float sa = Mathf.Clamp01(src.a * weight);
        if (sa <= 0f) return dst;
        float a = sa + dst.a * (1f - sa);
        if (a <= 0f) return Color.clear;
        return new Color(
            (src.r * sa + dst.r * dst.a * (1f - sa)) / a,
            (src.g * sa + dst.g * dst.a * (1f - sa)) / a,
            (src.b * sa + dst.b * dst.a * (1f - sa)) / a, a);
    }

    // Separate overlay above WaterV2 so placeholder bridges remain visible.
    public static void MakePlacementOverlay(Transform parent, int seed, Vector2 centerTiles, float sizeTiles, float tile,
        out Texture2D texture, out Sprite sprite)
    {
        texture = null;
        sprite = null;
        if (!YardTuning.ForestOnly.worldPlacement) return;
        WorldPlan plan = GetPlan(seed);
        YardTuning.PlacementGroup p = Placement;
        float minX = centerTiles.x - sizeTiles * 0.5f;
        float minY = centerTiles.y - sizeTiles * 0.5f;
        float maxX = minX + sizeTiles;
        float maxY = minY + sizeTiles;
        var local = new List<YardSave.LocationData>();
        foreach (YardSave.LocationData loc in plan.locations)
        {
            if (loc.type == LocWildArea) continue;
            if (loc.x + loc.radius < minX || loc.x - loc.radius > maxX ||
                loc.y + loc.radius < minY || loc.y - loc.radius > maxY) continue;
            local.Add(loc);
        }
        bool hasRoad = false;
        float pad = plan.roadHalfWidth + 1f;
        foreach (RoadPath road in plan.roads)
            if (road.maxX + pad >= minX && road.minX - pad <= maxX && road.maxY + pad >= minY && road.minY - pad <= maxY)
            { hasRoad = true; break; }
        if (local.Count == 0 && !hasRoad) return;

        int cells = Mathf.Max(1, Mathf.RoundToInt(sizeTiles));
        int ppc = Mathf.Clamp(p.overlayPixelsPerTile, 1, 4);
        int size = cells * ppc;
        float step = sizeTiles / size;
        var pixels = new Color[size * size];
        bool any = false;
        float roadHalf = plan.roadHalfWidth;

        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float wx = minX + (x + 0.5f) * step;
            float wy = minY + (y + 0.5f) * step;
            Color col = Color.clear;
            if (YardWorldBounds.IsInsideWorldTiles(wx, wy))
            {
                foreach (YardSave.LocationData loc in local)
                {
                    float dx = wx - loc.x, dy = wy - loc.y;
                    float r = loc.radius * 0.82f;
                    if (dx * dx + dy * dy >= r * r) continue;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    Color padColor = loc.type == LocCastle ? p.castleGroundColor :
                        loc.type == LocBanditGround ? p.campGroundColor : p.townGroundColor;
                    col = PlacementBlend(col, padColor, 1f - Smooth(r - 1.5f, r, d));
                }
                if (hasRoad)
                {
                    float d = plan.RoadDistance(wx, wy);
                    if (d < roadHalf + 0.7f)
                    {
                        Sample s = At(seed, wx, wy);
                        if (s.water >= 0.45f)
                        {
                            if (d <= roadHalf) col = d >= roadHalf * 0.78f ? p.bridgeRailColor : p.bridgeColor;
                        }
                        else
                            col = PlacementBlend(col, p.roadColor, 1f - Smooth(roadHalf - 0.5f, roadHalf + 0.55f, d));
                    }
                }
            }
            pixels[y * size + x] = col;
            if (col.a > 0f) any = true;
        }
        if (!any) return;

        texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.SetPixels(pixels);
        texture.Apply();
        sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f),
            size / (sizeTiles * tile), 0, SpriteMeshType.FullRect);
        var go = new GameObject("PlacementGround");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(centerTiles.x * tile, centerTiles.y * tile, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = p.overlaySortingOrder;
    }

    static void AddBox(Transform parent, Vector2 localPos, Vector2 size, Color color, int sortOrder)
    {
        var go = new GameObject("Marker");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(localPos.x, localPos.y, 0f);
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = PlaceholderBlock();
        sr.color = color;
        sr.sortingOrder = Placement.overlaySortingOrder + (sortOrder + 18);
    }
}
