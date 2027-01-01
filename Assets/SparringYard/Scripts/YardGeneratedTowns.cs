using System.Collections.Generic;
using UnityEngine;

// Generated towns at the town spots chosen by world placement.
// Each town is built from reusable placeholder pieces (houses, workshops, paths, fences,
// a well and a notice board spot) and gets townsfolk who use the existing NPC routines.
// The layout depends only on the world seed and the town id, so it is the same every time.
//
// Visuals: every piece is drawn by YardTownPieces.PlaceholderVisuals. To use approved art later,
// assign YardTownPieces.Visuals = new YourVisuals(); nothing else needs to change.
public class YardGeneratedTowns : MonoBehaviour
{
    public static YardGeneratedTowns Current { get; private set; }

    public class Piece
    {
        public string kind;          // house, inn, blacksmith, farm, well, notice_board, path, fence
        public Vector2 centerTiles;  // world tiles
        public Vector2 sizeTiles;
        public bool solid;
    }

    public class Town
    {
        public string id;
        public string label;
        public Vector2 centerTiles;
        public float radiusTiles;
        public GameObject root;
        public readonly List<Piece> pieces = new List<Piece>();
        public readonly List<Rect> solids = new List<Rect>(); // world units
        public readonly List<YardRoutine> npcs = new List<YardRoutine>();
        public YardTownNav nav;
    }

    readonly Dictionary<string, Town> active = new Dictionary<string, Town>();
    readonly Dictionary<string, YardSave.NpcRoutineData> savedNpcs = new Dictionary<string, YardSave.NpcRoutineData>();
    float checkTimer;
    float tile = 1f;

    public static YardTuning.GeneratedTownsGroup T
    {
        get
        {
            if (YardTuning.Current.generatedTowns == null) YardTuning.Current.generatedTowns = new YardTuning.GeneratedTownsGroup();
            return YardTuning.Current.generatedTowns;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= Enter;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += Enter;
        Enter(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), UnityEngine.SceneManagement.LoadSceneMode.Single);
    }

    static void Enter(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (YardSave.InMenu()) return;
        if (scene.name != YardSave.YardScene) return;
        if (!YardTuning.ForestOnly.generatedTowns) return;
        if (FindObjectOfType<YardGeneratedTowns>() != null) return;
        new GameObject("YardGeneratedTowns").AddComponent<YardGeneratedTowns>();
    }

    void Awake()
    {
        Current = this;
        if (YardTownPieces.Visuals == null) YardTownPieces.Visuals = new YardTownPieces.PlaceholderVisuals();
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    void Update()
    {
        if (!YardTuning.ForestOnly.generatedTowns) return;
        checkTimer -= Time.deltaTime;
        if (checkTimer > 0f) return;
        checkTimer = Mathf.Max(0.1f, T.checkSeconds);
        Refresh();
    }

    // Builds towns whose area overlaps a loaded chunk and removes towns whose chunks unloaded.
    void Refresh()
    {
        YardChunks chunks = YardChunks.Current;
        if (chunks == null || !chunks.RoutineWorldReady || !chunks.UsesBiomes || YardSave.PendingLoad) return;
        if (!T.enabled) return;
        tile = Mathf.Max(0.0001f, YardFit.TileWorld());

        var wanted = new HashSet<string>();
        foreach (YardSave.LocationData loc in YardWorldGen.GetPlan(chunks.WorldSeed).locations)
        {
            if (loc.type != YardWorldGen.LocTown) continue;
            if (!AnyChunkLoaded(chunks, loc)) continue;
            wanted.Add(loc.id);
            if (!active.ContainsKey(loc.id)) Build(chunks, loc);
        }

        var remove = new List<string>();
        foreach (var kvp in active)
            if (!wanted.Contains(kvp.Key)) remove.Add(kvp.Key);
        foreach (string id in remove) Remove(active[id]);
    }

    bool AnyChunkLoaded(YardChunks chunks, YardSave.LocationData loc)
    {
        Vector2 c = new Vector2(loc.x, loc.y) * tile;
        float r = (loc.radius + 2f) * tile;
        var near = new List<YardChunks.LoadedChunk>();
        chunks.FillNearbyChunks(c, r, near);
        return near.Count > 0;
    }

    public void CopyActiveTowns(List<Town> list)
    {
        list.Clear();
        foreach (Town town in active.Values) list.Add(town);
    }

    public bool TryGetNoticeBoard(Town town, out Vector2 position)
    {
        position = Vector2.zero;
        if (town == null) return false;
        foreach (Piece piece in town.pieces)
        {
            if (piece.kind != "notice_board") continue;
            position = piece.centerTiles * Mathf.Max(0.0001f, YardFit.TileWorld());
            return true;
        }
        return false;
    }

    void Remove(Town town)
    {
        foreach (YardRoutine npc in town.npcs)
        {
            if (npc == null) continue;
            savedNpcs[npc.NpcId] = npc.Capture();
            npc.gameObject.SetActive(false);
            Destroy(npc.gameObject);
        }
        if (town.root != null) Destroy(town.root);
        active.Remove(town.id);
    }

    // ---------------------------------------------------------------- layout

    static int TownSeed(int worldSeed, string id)
    {
        unchecked
        {
            uint h = (uint)worldSeed ^ 0x7f4a7c15u;
            for (int i = 0; i < id.Length; i++) h = (h ^ id[i]) * 16777619u;
            h ^= h >> 15; h *= 0x2c1b3c6du; h ^= h >> 12;
            return (int)h;
        }
    }

    void Build(YardChunks chunks, YardSave.LocationData loc)
    {
        var town = new Town { id = loc.id, label = loc.label, centerTiles = new Vector2(loc.x, loc.y), radiusTiles = loc.radius };
        town.root = new GameObject("GeneratedTown_" + loc.id);
        town.root.transform.SetParent(transform, false);
        active[loc.id] = town;

        var rng = new System.Random(TownSeed(chunks.WorldSeed, loc.id));
        YardTuning.GeneratedTownsGroup t = T;
        Vector2 c = town.centerTiles;
        float radius = Mathf.Max(6f, loc.radius);

        // Central square: well, and a notice board spot reserved for later.
        AddPiece(town, "well", c + new Vector2(-1.1f, 0.3f), new Vector2(t.wellSizeTiles, t.wellSizeTiles), true);
        if (YardTuning.ForestOnly.contracts)
            AddPiece(town, "notice_board", c + new Vector2(1.3f, 0.4f), new Vector2(t.noticeBoardWidthTiles, t.noticeBoardHeightTiles), true);

        // Buildings around the square. Roles are always present; extra houses vary by seed.
        var kinds = new List<string> { "inn", "blacksmith", "farm" };
        int houses = rng.Next(Mathf.Max(0, t.minExtraHouses), Mathf.Max(t.minExtraHouses, t.maxExtraHouses) + 1);
        for (int i = 0; i < houses; i++) kinds.Add("house");
        float startAngle = (float)rng.NextDouble() * Mathf.PI * 2f;
        float ring = Mathf.Min(radius - t.buildingDepthTiles * 0.5f - 1.6f, t.buildingRingTiles);
        var doors = new List<Vector2>();
        var placedKinds = new List<string>();
        for (int i = 0; i < kinds.Count; i++)
        {
            float angle = startAngle + i * Mathf.PI * 2f / kinds.Count;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 size = kinds[i] == "farm" ? new Vector2(t.buildingWidthTiles + 0.6f, t.buildingDepthTiles) :
                kinds[i] == "inn" ? new Vector2(t.buildingWidthTiles + 0.8f, t.buildingDepthTiles + 0.3f) :
                new Vector2(t.buildingWidthTiles, t.buildingDepthTiles);
            Vector2 pos = c + dir * ring;
            if (!DryFootprint(chunks, pos, size)) continue;
            AddPiece(town, kinds[i], pos, size, true);
            doors.Add(pos - dir * (size.y * 0.5f + 0.7f));
            placedKinds.Add(kinds[i]);

            // Path from the door to the central square.
            Vector2 from = c + dir * 2.2f;
            Vector2 to = doors[doors.Count - 1];
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / Mathf.Max(0.3f, t.pathWidthTiles * 0.8f)));
            for (int s = 0; s <= steps; s++)
                AddPiece(town, "path", Vector2.Lerp(from, to, (float)s / steps), Vector2.one * t.pathWidthTiles, false);
        }

        // Fence ring with gaps where a road enters the town.
        float fenceR = radius - 0.6f;
        int segments = Mathf.Max(12, Mathf.RoundToInt(fenceR * 2f * Mathf.PI / Mathf.Max(0.4f, t.fenceSpacingTiles)));
        YardWorldGen.WorldPlan plan = YardWorldGen.GetPlan(chunks.WorldSeed);
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * fenceR;
            if (plan.IsOnRoad(p.x, p.y, t.roadGapTiles)) continue;
            if (!DryFootprint(chunks, p, Vector2.one * 0.3f)) continue;
            AddPiece(town, "fence", p, new Vector2(t.fenceSpacingTiles * 0.9f, 0.25f), true, -a * Mathf.Rad2Deg);
        }

        town.nav = new YardTownNav(town, tile);
        if (YardTuning.ForestOnly.npcs) SpawnTownsfolk(town, c, doors, placedKinds, rng);
    }

    bool DryFootprint(YardChunks chunks, Vector2 centerTiles, Vector2 sizeTiles)
    {
        for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++)
        {
            float tx = centerTiles.x + x * sizeTiles.x * 0.5f;
            float ty = centerTiles.y + y * sizeTiles.y * 0.5f;
            if (!YardWorldBounds.IsInsideWorldTiles(tx, ty)) return false;
            if (YardWorldGen.At(chunks.WorldSeed, tx, ty).water > 0.05f) return false;
        }
        return true;
    }

    void AddPiece(Town town, string kind, Vector2 centerTiles, Vector2 sizeTiles, bool solid, float rotationDeg = 0f)
    {
        var piece = new Piece { kind = kind, centerTiles = centerTiles, sizeTiles = sizeTiles, solid = solid };
        town.pieces.Add(piece);
        YardTownPieces.Visuals.Create(town.root.transform, piece, tile, rotationDeg);
        if (!solid) return;
        Vector2 size = sizeTiles * tile;
        // Fences are thin; use their unrotated footprint's smaller side along both axes is wrong,
        // so rotated fences block a small square around the post line.
        if (kind == "fence") size = new Vector2(Mathf.Max(sizeTiles.x, sizeTiles.y), Mathf.Max(sizeTiles.x, sizeTiles.y)) * tile * 0.8f;
        Vector2 center = centerTiles * tile;
        Vector2 corner = center - size * 0.5f;
        town.solids.Add(new Rect(corner.x, corner.y, size.x, size.y));
    }

    // ---------------------------------------------------------------- townsfolk

    void SpawnTownsfolk(Town town, Vector2 c, List<Vector2> doors, List<string> kinds, System.Random rng)
    {
        YardTuning.GeneratedTownsGroup t = T;
        Vector2 plaza = town.nav.NearestFree((c + new Vector2(0f, -1.6f)) * tile);
        Vector2 meal = plaza;
        int housesUsed = 0;
        var houseDoors = new List<Vector2>();
        for (int i = 0; i < kinds.Count; i++) if (kinds[i] == "house") houseDoors.Add(doors[i]);

        for (int i = 0; i < kinds.Count; i++)
        {
            string role;
            Color color;
            switch (kinds[i])
            {
                case "inn": role = "Innkeeper"; color = t.innkeeperColor; break;
                case "blacksmith": role = "Blacksmith"; color = t.blacksmithColor; break;
                case "farm": role = "Farmer"; color = t.farmerColor; break;
                default: continue;
            }
            Vector2 work = town.nav.NearestFree(doors[i] * tile);
            Vector2 home = work;
            if (houseDoors.Count > 0)
            {
                home = town.nav.NearestFree(houseDoors[housesUsed % houseDoors.Count] * tile);
                housesUsed++;
            }
            float stagger = (float)rng.NextDouble() * Mathf.Max(0f, t.maxStaggerMinutes);
            SpawnNpc(town, town.id + "_" + role.ToLowerInvariant(), role, color, stagger, home, work, meal, plaza);
        }

        // Remaining houses get a resident who wanders and rests at home.
        for (int h = housesUsed; h < houseDoors.Count; h++)
        {
            Vector2 home = town.nav.NearestFree(houseDoors[h] * tile);
            float stagger = (float)rng.NextDouble() * Mathf.Max(0f, t.maxStaggerMinutes);
            SpawnNpc(town, town.id + "_villager_" + h, "Villager", t.villagerColor, stagger, home, plaza, meal, plaza);
        }
    }

    void SpawnNpc(Town town, string id, string role, Color color, float stagger, Vector2 home, Vector2 work, Vector2 meal, Vector2 plaza)
    {
        if (!YardTuning.ForestOnly.npcs) return;
        var go = new GameObject("TownNpc_" + id);
        go.transform.SetParent(town.root.transform, false);
        go.transform.position = home;
        YardRoutine npc = go.AddComponent<YardRoutine>();
        npc.SetNavigation(town.nav);
        npc.Configure(id, role, color, stagger, home, work, meal, plaza);
        YardSave.NpcRoutineData saved;
        if (savedNpcs.TryGetValue(id, out saved))
        {
            float now = YardTime.Current != null ? YardTime.Current.GameMinutes : YardTuning.Current.time.startHour * 60f;
            npc.ApplySaved(saved, now);
        }
        town.npcs.Add(npc);
    }

    // ---------------------------------------------------------------- saving

    // Adds townsfolk from unloaded towns so their saved state is not lost.
    public static void AppendSavedNpcs(List<YardSave.NpcRoutineData> list)
    {
        if (Current == null || list == null) return;
        foreach (var kvp in Current.savedNpcs)
        {
            bool present = false;
            foreach (YardSave.NpcRoutineData d in list)
                if (d != null && d.npcId == kvp.Key) { present = true; break; }
            if (!present) list.Add(kvp.Value);
        }
    }

    public static void LoadSavedNpcs(List<YardSave.NpcRoutineData> list)
    {
        if (Current == null) return;
        foreach (Town town in new List<Town>(Current.active.Values)) Current.Remove(town);
        Current.savedNpcs.Clear();
        if (list == null) return;
        foreach (YardSave.NpcRoutineData d in list)
            if (d != null && !string.IsNullOrEmpty(d.npcId)) Current.savedNpcs[d.npcId] = d;
        Current.checkTimer = 0f;
    }

    // ---------------------------------------------------------------- collision

    public static Vector2 PushOutOfTownPieces(Vector2 feet, float pad)
    {
        if (Current == null) return feet;
        foreach (Town town in Current.active.Values)
        {
            for (int i = 0; i < town.solids.Count; i++)
            {
                Rect r = town.solids[i];
                float minX = r.x - pad, maxX = (r.x + r.width) + pad, minY = r.y - pad, maxY = (r.y + r.height) + pad;
                if (feet.x <= minX || feet.x >= maxX || feet.y <= minY || feet.y >= maxY) continue;
                float left = feet.x - minX, right = maxX - feet.x, down = feet.y - minY, up = maxY - feet.y;
                float nearest = Mathf.Min(Mathf.Min(left, right), Mathf.Min(down, up));
                if (nearest == left) feet.x = minX;
                else if (nearest == right) feet.x = maxX;
                else if (nearest == down) feet.y = minY;
                else feet.y = maxY;
            }
        }
        return feet;
    }
}

// Placeholder drawing for town pieces. Replace by assigning YardTownPieces.Visuals.
public static class YardTownPieces
{
    public interface IVisuals
    {
        void Create(Transform parent, YardGeneratedTowns.Piece piece, float tile, float rotationDeg);
    }

    public static IVisuals Visuals;

    public class PlaceholderVisuals : IVisuals
    {
        static Sprite block;

        static Sprite Block()
        {
            if (block != null) return block;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            var px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = Color.white;
            tex.SetPixels(px);
            tex.Apply();
            block = Sprite.Create(tex, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f);
            return block;
        }

        static Color ColorFor(string kind)
        {
            YardTuning.GeneratedTownsGroup t = YardGeneratedTowns.T;
            switch (kind)
            {
                case "inn": return t.innColor;
                case "blacksmith": return t.blacksmithBuildingColor;
                case "farm": return t.farmColor;
                case "well": return t.wellColor;
                case "notice_board": return t.noticeBoardColor;
                case "path": return t.pathColor;
                case "fence": return t.fenceColor;
                default: return t.houseColor;
            }
        }

        static string LabelFor(string kind)
        {
            switch (kind)
            {
                case "inn": return "Tavern";
                case "blacksmith": return "Blacksmith";
                case "farm": return "Farm";
                case "well": return "Well";
                case "notice_board": return "Notice Board";
                case "house": return "House";
                default: return null;
            }
        }

        public void Create(Transform parent, YardGeneratedTowns.Piece piece, float tile, float rotationDeg)
        {
            var go = new GameObject("TownPiece_" + piece.kind);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(piece.centerTiles.x * tile, piece.centerTiles.y * tile, 0f);
            go.transform.localScale = new Vector3(piece.sizeTiles.x * tile, piece.sizeTiles.y * tile, 1f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, rotationDeg);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Block();
            sr.color = ColorFor(piece.kind);
            bool ground = piece.kind == "path";
            sr.sortingOrder = ground ? -14 : YardFit.FootOrder((piece.centerTiles.y - piece.sizeTiles.y * 0.5f) * tile);
            Sprite cozyTown = YardCozyArt.TownPieceSprite(piece.kind, piece.centerTiles, piece.sizeTiles);
            if (cozyTown != null)
            {
                sr.enabled = false;
                var artGo = new GameObject("CozyTownArt");
                artGo.transform.SetParent(go.transform, false);
                artGo.transform.localPosition = new Vector3(0f, -0.5f, 0f);
                float sx = Mathf.Abs(go.transform.localScale.x) > 0.0001f ? 1f / go.transform.localScale.x : 1f;
                float sy = Mathf.Abs(go.transform.localScale.y) > 0.0001f ? 1f / go.transform.localScale.y : 1f;
                artGo.transform.localScale = new Vector3(sx, sy, 1f);
                var artSr = artGo.AddComponent<SpriteRenderer>();
                artSr.sprite = cozyTown;
                artSr.sortingOrder = sr.sortingOrder;
            }

            string label = LabelFor(piece.kind);
            if (label == null) return;
            var lbl = new GameObject("Label");
            lbl.transform.SetParent(go.transform, false);
            lbl.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            lbl.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, piece.sizeTiles.x), 1f / Mathf.Max(0.01f, piece.sizeTiles.y), 1f);
            var tm = lbl.AddComponent<TextMesh>();
            tm.text = label;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.characterSize = 0.05f * tile;
            tm.fontSize = 32;
            tm.color = new Color(0.98f, 0.95f, 0.85f, 1f);
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null) tm.font = font;
            MeshRenderer mr = tm.GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = 7900;
        }
    }
}

// Walking space for one generated town: blocked by its solid pieces, water and the area outside the town.
public class YardTownNav : IYardNpcNavigation
{
    readonly YardGeneratedTowns.Town town;
    readonly float tile;

    public YardTownNav(YardGeneratedTowns.Town town, float tile)
    {
        this.town = town;
        this.tile = tile;
    }

    public bool IsBlocked(Vector2 p)
    {
        if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsInfinity(p.x) || float.IsInfinity(p.y)) return true;
        Vector2 c = town.centerTiles * tile;
        float r = town.radiusTiles * tile;
        if ((p - c).sqrMagnitude > r * r) return true;
        float pad = tile * 0.3f;
        foreach (Rect s in town.solids)
            if (p.x > s.x - pad && p.x < (s.x + s.width) + pad && p.y > s.y - pad && p.y < (s.y + s.height) + pad) return true;
        YardChunks chunks = YardChunks.Current;
        if (chunks != null && chunks.IsDeepWater(p)) return true;
        return false;
    }

    public bool ClearLine(Vector2 a, Vector2 b)
    {
        float spacing = Mathf.Max(0.05f, tile * 0.2f);
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / spacing));
        for (int i = 0; i <= steps; i++)
            if (IsBlocked(Vector2.Lerp(a, b, (float)i / steps))) return false;
        return true;
    }

    public Vector2 NearestFree(Vector2 p)
    {
        if (!IsBlocked(p)) return p;
        for (int ring = 1; ring <= 12; ring++)
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI * 2f / 12f;
            Vector2 q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ring * tile * 0.5f;
            if (!IsBlocked(q)) return q;
        }
        return p;
    }

    // Straight route when clear; otherwise a small grid search inside the town.
    public bool FindPath(Vector2 from, Vector2 to, List<Vector2> path)
    {
        path.Clear();
        if (ClearLine(from, to))
        {
            path.Add(to);
            return true;
        }
        float step = tile * 0.5f;
        Vector2 origin = town.centerTiles * tile;
        int half = Mathf.CeilToInt(town.radiusTiles * tile / step) + 1;
        int n = half * 2 + 1;
        int start = NearestCell(from, origin, step, half, n);
        int goal = NearestCell(to, origin, step, half, n);
        if (start < 0 || goal < 0) return false;

        var prev = new int[n * n];
        for (int i = 0; i < prev.Length; i++) prev[i] = -1;
        var queue = new Queue<int>();
        queue.Enqueue(start);
        prev[start] = start;
        int[] dx = { 1, -1, 0, 0 };
        int[] dy = { 0, 0, 1, -1 };
        while (queue.Count > 0 && prev[goal] < 0)
        {
            int cur = queue.Dequeue();
            int cx = cur % n, cy = cur / n;
            for (int d = 0; d < 4; d++)
            {
                int nx = cx + dx[d], ny = cy + dy[d];
                if (nx < 0 || ny < 0 || nx >= n || ny >= n) continue;
                int ni = ny * n + nx;
                if (prev[ni] >= 0 || IsBlocked(Cell(nx, ny, origin, step, half))) continue;
                prev[ni] = cur;
                queue.Enqueue(ni);
            }
        }
        if (prev[goal] < 0) return false;
        var raw = new List<Vector2>();
        for (int i = goal; i != start; i = prev[i]) raw.Add(Cell(i % n, i / n, origin, step, half));
        raw.Reverse();
        raw.Add(to);
        path.AddRange(raw);
        return true;
    }

    static Vector2 Cell(int x, int y, Vector2 origin, float step, int half)
    {
        return origin + new Vector2((x - half) * step, (y - half) * step);
    }

    int NearestCell(Vector2 p, Vector2 origin, float step, int half, int n)
    {
        int best = -1;
        float bestD = float.MaxValue;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            Vector2 c = Cell(x, y, origin, step, half);
            if (IsBlocked(c)) continue;
            float d = (c - p).sqrMagnitude;
            if (d < bestD) { bestD = d; best = y * n + x; }
        }
        return best;
    }
}
