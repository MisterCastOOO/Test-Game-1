using System.Collections.Generic;
using UnityEngine;

// Rabbits and deer in the chunk world. Each animal belongs to the chunk where it
// was generated, and that chunk saves whether it is alive or dead.
public class YardAnimal : MonoBehaviour
{
    public const int Rabbit = 0;
    public const int Deer = 1;

    public static YardTuning.HuntingGroup T
    {
        get
        {
            YardTuning tuning = YardTuning.Current;
            if (tuning.hunting == null) tuning.hunting = new YardTuning.HuntingGroup();
            return tuning.hunting;
        }
    }

    public static float Now
    {
        get { return YardTime.Current != null ? YardTime.Current.GameMinutes : YardTuning.Current.time.startHour * 60f; }
    }

    YardChunks world;
    YardChunks.LoadedChunk home;
    YardSave.AnimalData state;
    TopDownWalker player;
    SpriteRenderer body;
    CircleCollider2D col;
    float tile = 1f;
    bool fleeing;
    bool retired;
    float fleeTimer;
    float flash;
    float wanderTimer;
    float bob;
    bool wandering;
    bool wanderLeft;
    Vector2 wanderTarget;
    readonly List<YardChunks.LoadedChunk> nearby = new List<YardChunks.LoadedChunk>(4);
    static readonly float[] Angles = { 0f, 40f, -40f, 80f, -80f, 120f, -120f, 160f, -160f };

    static Sprite rabbitSprite;
    static Sprite deerSprite;
    static Sprite hideSprite;

    bool IsDeer { get { return state.kind == Deer; } }
    public bool Alive { get { return !retired && state != null && !state.dead; } }

    public static YardSave.AnimalData Copy(YardSave.AnimalData s)
    {
        return new YardSave.AnimalData
        {
            id = s.id, kind = s.kind, x = s.x, y = s.y,
            homeX = s.homeX, homeY = s.homeY,
            health = s.health, dead = s.dead, diedAt = s.diedAt
        };
    }

    public static YardAnimal Create(YardChunks world, YardChunks.LoadedChunk home, YardSave.AnimalData state, float tile)
    {
        var go = new GameObject(state.kind == Deer ? "Deer (placeholder)" : "Rabbit (placeholder)");
        go.transform.SetParent(home.root.transform, false);
        var animal = go.AddComponent<YardAnimal>();
        animal.world = world;
        animal.home = home;
        animal.state = state;
        animal.tile = tile;
        animal.col = go.AddComponent<CircleCollider2D>();
        animal.col.radius = tile * (state.kind == Deer ? 0.55f : 0.45f);

        var visual = new GameObject("Visual");
        visual.transform.SetParent(go.transform, false);
        // The root is the hit point, level with the player's center like other combat targets.
        visual.transform.localPosition = new Vector3(0f, -tile, 0f);
        animal.body = visual.AddComponent<SpriteRenderer>();
        animal.body.sprite = AnimalSprite(state.kind);
        visual.transform.localScale = new Vector3(tile, tile, 1f);
        animal.wanderTimer = Random.Range(1f, 5f);
        animal.wanderLeft = Random.Range(0, 2) == 0;
        animal.Place();
        return animal;
    }

    public void Retire()
    {
        retired = true;
        if (col != null) col.enabled = false;
    }

    void Place()
    {
        transform.position = new Vector3(state.x, state.y + tile, 0f);
        if (body != null) body.sortingOrder = YardFit.FootOrder(state.y);
    }

    // Returns true only for the hit that killed this animal.
    public bool Hit(int amount)
    {
        if (!Alive || amount <= 0) return false;
        state.health = Mathf.Max(0, state.health - amount);
        flash = 0.15f;
        fleeing = true;
        fleeTimer = 3f;
        wandering = false;
        if (state.health > 0) return false;

        state.dead = true;
        state.diedAt = Now;
        col.enabled = false;
        YardTuning.HuntingGroup t = T;
        int meat = Mathf.Max(0, IsDeer ? t.deerMeat : t.rabbitMeat);
        int hides = Mathf.Max(0, IsDeer ? t.deerHides : t.rabbitHides);
        int total = meat + hides;
        Vector2 origin = new Vector2(state.x, state.y);
        float start = Random.Range(0f, Mathf.PI * 2f);
        for (int i = 0; i < total; i++)
        {
            float angle = start + i * Mathf.PI * 2f / Mathf.Max(1, total);
            Vector2 dir = SafeDropDirection(origin, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)));
            if (i < meat) YardTwig.Spawn(origin, dir, "rawmeat", "Items/RawMeat", 0.45f);
            else YardTwig.Spawn(origin, dir, "hide", "Items/Hide", 0.45f);
        }
        body.enabled = false;
        Destroy(gameObject);
        return true;
    }

    // Keep hunting loot on dry, loaded ground where the player can collect it.
    Vector2 SafeDropDirection(Vector2 origin, Vector2 desired)
    {
        for (int a = 0; a < 8; a++)
        {
            // Prefer the original direction, then alternate to either side.
            int turn = a == 0 ? 0 : ((a + 1) / 2) * (a % 2 == 1 ? 1 : -1);
            float rad = turn * 45f * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(
                desired.x * Mathf.Cos(rad) - desired.y * Mathf.Sin(rad),
                desired.x * Mathf.Sin(rad) + desired.y * Mathf.Cos(rad));
            bool safe = true;
            for (int k = 1; k <= 5; k++)
            {
                // Drops hop at most about 0.84 tiles.
                Vector2 p = origin + dir * (tile * 0.2f * k);
                if (world.IsDeepWater(p) || !world.IsChunkLoaded(p))
                {
                    safe = false;
                    break;
                }
            }
            if (safe) return dir;
        }
        return Vector2.zero; // Land at the animal's feet.
    }

    public int KillXp { get { return Mathf.Max(0, IsDeer ? T.deerKillXp : T.rabbitKillXp); } }

    public static bool ReadyToRespawn(YardSave.AnimalData s)
    {
        float days = T.respawnGameDays;
        return s.dead && days > 0f && Now - s.diedAt >= days * 1440f;
    }

    void Update()
    {
        if (!Alive || world == null || Time.deltaTime <= 0f) return;
        bool sleeping = YardSleep.IsSleeping;

        if (flash > 0f)
        {
            flash -= Time.deltaTime;
            body.color = new Color(1f, 0.6f, 0.6f, 1f);
        }
        else body.color = Color.white;

        if (sleeping) return;
        if (player == null) player = world.Player;
        YardTuning.HuntingGroup t = T;
        Vector2 pos = new Vector2(state.x, state.y);
        bool playerHere = player != null && player.Alive && !YardDeath.InDeath;
        Vector2 away = Vector2.right;
        float distance = float.MaxValue;
        if (playerHere)
        {
            away = pos - player.Feet();
            distance = away.magnitude / tile;
            away = away.sqrMagnitude > 0.000001f ? away.normalized : Vector2.right;
        }
        else fleeing = false;

        float detect = IsDeer ? t.deerFleeDistance : t.rabbitFleeDistance;
        if (playerHere && distance <= detect) fleeing = true;
        fleeTimer = Mathf.Max(0f, fleeTimer - Time.deltaTime);

        if (fleeing && playerHere)
        {
            float calm = Mathf.Max(detect, t.calmDistance);
            if (distance > calm && fleeTimer <= 0f)
            {
                fleeing = false;
                wandering = false;
                wanderTimer = Random.Range(2f, 4f);
            }
        }

        bool moved = false;
        if (fleeing && playerHere)
        {
            float speed = IsDeer ? t.deerFleeSpeed : t.rabbitFleeSpeed;
            if (IsDeer && state.health < Mathf.Max(1, t.deerHealth))
                speed *= Mathf.Max(1f, t.hurtDeerSpeedMultiplier);
            float step = Mathf.Max(0f, speed) * tile * Time.deltaTime;
            foreach (float angle in Angles)
            {
                float rad = angle * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(
                    away.x * Mathf.Cos(rad) - away.y * Mathf.Sin(rad),
                    away.x * Mathf.Sin(rad) + away.y * Mathf.Cos(rad));
                // Look a little ahead so the animal turns before it reaches an obstacle.
                if (!CanMove(pos, pos + dir * Mathf.Max(step, tile * 0.2f))) continue;
                Move(dir, step);
                moved = true;
                break;
            }
        }
        else
        {
            if (wandering)
            {
                Vector2 delta = wanderTarget - pos;
                float step = Mathf.Max(0f, t.wanderSpeed) * tile * Time.deltaTime;
                if (delta.magnitude <= Mathf.Max(step, tile * 0.02f))
                {
                    wandering = false;
                    wanderTimer = Random.Range(2f, 6f);
                }
                else
                {
                    Vector2 dir = delta.normalized;
                    if (CanMove(pos, pos + dir * step))
                    {
                        Move(dir, step);
                        moved = true;
                    }
                    else
                    {
                        // Go around the obstacle instead of repeatedly trying the same blocked path home.
                        wandering = false;
                        wanderTimer = Random.Range(1f, 3f);
                        for (int a = 1; a < Angles.Length; a++)
                        {
                            int index = wanderLeft ? a : (a % 2 == 1 ? a + 1 : a - 1);
                            float rad = Angles[index] * Mathf.Deg2Rad;
                            Vector2 side = new Vector2(
                                dir.x * Mathf.Cos(rad) - dir.y * Mathf.Sin(rad),
                                dir.x * Mathf.Sin(rad) + dir.y * Mathf.Cos(rad));
                            float look = Mathf.Max(step, tile * 0.8f);
                            if (!CanMove(pos, pos + side * (look * 0.5f)) || !CanMove(pos + side * (look * 0.5f), pos + side * look)) continue;
                            wanderTarget = pos + side * look;
                            wandering = true;
                            Move(side, Mathf.Min(step, look));
                            moved = true;
                            break;
                        }
                    }
                }
            }
            else
            {
                wanderTimer -= Time.deltaTime;
                if (wanderTimer <= 0f)
                {
                    Vector2 center = new Vector2(state.homeX, state.homeY);
                    wanderTarget = Vector2.Distance(pos, center) > tile * 6f
                        ? center
                        : center + Random.insideUnitCircle * (tile * 2.5f);
                    wandering = true;
                }
            }
        }
        if (moved) bob += Time.deltaTime * (fleeing ? 12f : 6f);
        float hop = moved && !IsDeer ? Mathf.Abs(Mathf.Sin(bob)) * tile * 0.12f : 0f;
        body.transform.localPosition = new Vector3(0f, -tile + hop, 0f);
        Place();
    }

    void Move(Vector2 dir, float step)
    {
        state.x += dir.x * step;
        state.y += dir.y * step;
        if (Mathf.Abs(dir.x) > 0.05f) body.flipX = dir.x < 0f;
    }

    bool CanMove(Vector2 from, Vector2 to)
    {
        float half = world.ChunkWorld() * 0.5f - tile * 0.3f;
        float cx = home.coord.x * world.ChunkWorld();
        float cy = home.coord.y * world.ChunkWorld();
        if (Mathf.Abs(to.x - cx) > half || Mathf.Abs(to.y - cy) > half) return false;
        if (world.IsDeepWater(to) && !world.IsDeepWater(from)) return false;

        float extra = IsDeer ? 0.15f : 0f;
        world.FillNearbyChunks(to, tile * 2f, nearby);
        for (int c = 0; c < nearby.Count; c++)
        {
            YardChunks.LoadedChunk chunk = nearby[c];
            for (int i = 0; i < chunk.trees.Count; i++)
            {
                YardTree tree = chunk.trees[i];
                if (tree == null) continue;
                if (tree.Down)
                {
                    if (tree.IsCleared) continue;
                    Bounds b = tree.FallenBody();
                    if (to.x > b.min.x && to.x < b.max.x && to.y > b.min.y && to.y < b.max.y)
                    {
                        // A tree may have fallen on this animal. Let it walk out by the nearest edge.
                        bool inside = from.x > b.min.x && from.x < b.max.x && from.y > b.min.y && from.y < b.max.y;
                        if (!inside || Depth(b, to) >= Depth(b, from)) return false;
                    }
                    continue;
                }
                if (Near(from, to, tree.transform.position, (0.55f + extra) * tile)) return false;
            }
            for (int i = 0; i < chunk.boulders.Count; i++)
            {
                YardBoulder rock = chunk.boulders[i];
                if (rock != null && !rock.IsBroken && Near(from, to, rock.transform.position, (0.4f + extra) * tile)) return false;
            }
            for (int i = 0; i < chunk.bushes.Count; i++)
            {
                YardBush bush = chunk.bushes[i];
                if (bush != null && !bush.IsBroken && Near(from, to, bush.transform.position, (0.3f + extra) * tile)) return false;
            }
        }
        for (int i = 0; i < YardCamp.ActiveCamps.Count; i++)
        {
            YardCamp camp = YardCamp.ActiveCamps[i];
            if (camp != null && Near(from, to, camp.transform.position, 0.5f * tile)) return false;
        }
                return true;
    }

    static float Depth(Bounds b, Vector2 p)
    {
        return Mathf.Min(Mathf.Min(p.x - b.min.x, b.max.x - p.x), Mathf.Min(p.y - b.min.y, b.max.y - p.y));
    }

    static bool Near(Vector2 from, Vector2 to, Vector2 obstacle, float radius)
    {
        float next = (to - obstacle).sqrMagnitude;
        if (next >= radius * radius) return false;
        float before = (from - obstacle).sqrMagnitude;
        // If an animal is already touching something, let it move away.
        return before >= radius * radius || next <= before;
    }

    // ---- Placeholder shapes, drawn at runtime until approved art exists. ----

    static void Ellipse(Color[] pixels, int w, int h, float cx, float cy, float rx, float ry, Color color)
    {
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f - cx) / rx;
                float dy = (y + 0.5f - cy) / ry;
                if (dx * dx + dy * dy <= 1f) pixels[y * w + x] = color;
            }
    }

    static Sprite Make(Color[] pixels, int w, int h, Vector2 pivot)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, w, h), pivot, 64f);
    }

    static Sprite AnimalSprite(int kind)
    {
        Color eye = new Color(0.12f, 0.09f, 0.07f, 1f);
        if (kind == Rabbit)
        {
            if (rabbitSprite != null) return rabbitSprite;
            const int w = 48, h = 56;
            var p = new Color[w * h];
            Color fur = new Color(0.78f, 0.75f, 0.68f, 1f);
            Color dark = new Color(0.53f, 0.48f, 0.42f, 1f);
            Ellipse(p, w, h, 17, 5, 7, 5, dark);
            Ellipse(p, w, h, 32, 5, 5, 5, dark);
            Ellipse(p, w, h, 21, 18, 16, 13, fur);
            Ellipse(p, w, h, 7, 21, 6, 6, Color.white);
            Ellipse(p, w, h, 33, 40, 4, 14, fur);
            Ellipse(p, w, h, 41, 39, 4, 12, dark);
            Ellipse(p, w, h, 35, 28, 11, 10, fur);
            Ellipse(p, w, h, 39, 30, 2, 2, eye);
            rabbitSprite = Make(p, w, h, new Vector2(0.5f, 0f));
            return rabbitSprite;
        }
        if (deerSprite != null) return deerSprite;
        {
            const int w = 96, h = 112;
            var p = new Color[w * h];
            Color fur = new Color(0.55f, 0.32f, 0.16f, 1f);
            Color dark = new Color(0.35f, 0.21f, 0.11f, 1f);
            for (int i = 0; i < 4; i++)
                Ellipse(p, w, h, 24 + i * 14, 23, 4, 23, dark);
            Ellipse(p, w, h, 46, 51, 32, 18, fur);
            Ellipse(p, w, h, 15, 57, 8, 5, Color.white);
            Ellipse(p, w, h, 71, 66, 10, 23, fur);
            Ellipse(p, w, h, 77, 83, 12, 10, fur);
            Ellipse(p, w, h, 87, 80, 8, 6, fur);
            Ellipse(p, w, h, 68, 88, 9, 4, dark);
            for (int i = 0; i < 18; i++)
            {
                Ellipse(p, w, h, 72 - i * 0.25f, 91 + i, 2, 2, dark);
                Ellipse(p, w, h, 80 + i * 0.35f, 91 + i, 2, 2, dark);
            }
            for (int i = 0; i < 10; i++)
            {
                Ellipse(p, w, h, 69 - i, 100 + i * 0.5f, 2, 2, dark);
                Ellipse(p, w, h, 83 + i, 100 + i * 0.5f, 2, 2, dark);
            }
            Ellipse(p, w, h, 81, 85, 2, 2, eye);
            deerSprite = Make(p, w, h, new Vector2(0.5f, 0f));
            return deerSprite;
        }
    }

    public static Sprite HideSprite()
    {
        Sprite art = Resources.Load<Sprite>("Items/Hide");
        if (art != null) return art;
        if (hideSprite != null) return hideSprite;
        const int w = 32, h = 32;
        var p = new Color[w * h];
        Color edge = new Color(0.48f, 0.32f, 0.19f, 1f);
        Color fill = new Color(0.78f, 0.61f, 0.40f, 1f);
        for (int i = 0; i < 4; i++)
        {
            float x = (i % 2 == 0) ? 8f : 24f;
            float y = (i < 2) ? 8f : 24f;
            Ellipse(p, w, h, x, y, 5f, 5f, edge);
        }
        Ellipse(p, w, h, 16, 16, 12, 13, edge);
        Ellipse(p, w, h, 16, 16, 10, 11, fill);
        hideSprite = Make(p, w, h, new Vector2(0.5f, 0.5f));
        return hideSprite;
    }
}

public partial class YardChunks
{
    public TopDownWalker Player { get { return player; } }
    public bool IsChunkLoaded(Vector2 position) { return loadedChunks.ContainsKey(WorldToChunk(position)); }
    float animalRespawnCheck;

    // Called by BeginLoadChunk. Uses its own random sequence, so trees and resources stay where they were.
    void LoadAnimals(LoadedChunk chunk, YardSave.ChunkData saved)
    {
        if (saved != null && saved.animals != null && saved.animals.Count > 0)
        {
            foreach (YardSave.AnimalData s in saved.animals)
                if (s != null) chunk.animals.Add(YardAnimal.Copy(s));
        }
        else
        {
            PlanAnimals(chunk);
        }

        var views = new List<YardAnimal>();
        foreach (YardSave.AnimalData s in chunk.animals)
        {
            if (YardAnimal.ReadyToRespawn(s) && RespawnSpotClear(s)) ReviveAnimal(s);
            if (!s.dead) views.Add(YardAnimal.Create(this, chunk, s, tile));
        }
        chunk.animalViews = views;
    }

    // Wait until the player is a little way off instead of appearing right beside them.
    bool RespawnSpotClear(YardSave.AnimalData s)
    {
        return player == null || Vector2.Distance(player.Feet(), new Vector2(s.homeX, s.homeY)) >= tile * 4f;
    }

    static void ReviveAnimal(YardSave.AnimalData s)
    {
        YardTuning.HuntingGroup t = YardAnimal.T;
        s.dead = false;
        s.diedAt = 0f;
        s.health = Mathf.Max(1, s.kind == YardAnimal.Deer ? t.deerHealth : t.rabbitHealth);
        s.x = s.homeX;
        s.y = s.homeY;
    }

    void PlanAnimals(LoadedChunk chunk)
    {
        YardTuning.HuntingGroup t = YardAnimal.T;
        int cx = chunk.coord.x;
        int cy = chunk.coord.y;
        float cw = ChunkWorld();
        var rng = new System.Random(YardScatter.ChunkSeed(unchecked(WorldSeed + 7301), cx, cy));

        YardWorldGen.Biome biome = YardWorldGen.Biome.Forest;
        if (UsesBiomes)
        {
            // Dominant land biome from nine samples across the chunk.
            var votes = new int[5];
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    YardWorldGen.Sample sample = YardWorldGen.At(WorldSeed,
                        (cx * cw + x * cw / 3f) / tile, (cy * cw + y * cw / 3f) / tile);
                    votes[(int)sample.Dominant]++;
                }
            int best = 0;
            for (int i = 1; i < 4; i++)
                if (votes[i] > votes[best]) best = i;
            if (votes[best] == 0) return;
            biome = (YardWorldGen.Biome)best;
        }

        YardTuning.HuntingArea area = Area(t, biome);
        if (area == null) return;
        for (int kind = 0; kind < 2; kind++)
        {
            int count = Mathf.Clamp(kind == YardAnimal.Deer ? area.deer : area.rabbits, 0, 50);
            for (int n = 0; n < count; n++)
            {
                for (int attempt = 0; attempt < 80; attempt++)
                {
                    Vector2 p;
                    bool nearStart = cx == 0 && cy == 0 && n == 0 && t.animalsNearStart && attempt < 40;
                    if (nearStart)
                    {
                        // The first rabbit and deer of the starting chunk stand near the starting clearing.
                        float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                        float distance = 8f + (float)rng.NextDouble() * 3f;
                        p = new Vector2(Mathf.Cos(angle) * distance * tile, Mathf.Sin(angle) * distance * tile);
                    }
                    else
                    {
                        float inset = tile * 1f;
                        p = new Vector2(
                            cx * cw - cw * 0.5f + inset + (float)rng.NextDouble() * (cw - inset * 2f),
                            cy * cw - cw * 0.5f + inset + (float)rng.NextDouble() * (cw - inset * 2f));
                    }
                    // The smallest chunk is 16 tiles wide; keep the starting animals inside it.
                    if (WorldToChunk(p) != chunk.coord) continue;
                    if (Mathf.Abs(p.x - cx * cw) > cw * 0.5f - tile * 0.5f ||
                        Mathf.Abs(p.y - cy * cw) > cw * 0.5f - tile * 0.5f) continue;
                    if (cx == 0 && cy == 0 && p.magnitude < tile * 6f) continue;

                    if (UsesBiomes)
                    {
                        YardWorldGen.Sample sample = YardWorldGen.At(WorldSeed, p.x / tile, p.y / tile);
                        if (sample.water > 0.05f || sample.shore > 0.55f) continue;
                        if (!nearStart && attempt < 30 && sample.Dominant != biome) continue;
                    }
                    if (!AnimalSpotFree(chunk, p)) continue;

                    chunk.animals.Add(new YardSave.AnimalData
                    {
                        id = kind * 100 + n,
                        kind = kind,
                        x = p.x, y = p.y,
                        homeX = p.x, homeY = p.y,
                        health = Mathf.Max(1, kind == YardAnimal.Deer ? t.deerHealth : t.rabbitHealth),
                        dead = false
                    });
                    break;
                }
            }
        }
    }

    static YardTuning.HuntingArea Area(YardTuning.HuntingGroup t, YardWorldGen.Biome biome)
    {
        switch (biome)
        {
            case YardWorldGen.Biome.DeepWoods: return t.deepWoods;
            case YardWorldGen.Biome.Plains: return t.plains;
            case YardWorldGen.Biome.Hills: return t.hills;
            case YardWorldGen.Biome.Water: return null;
            default: return t.forest;
        }
    }

    bool AnimalSpotFree(LoadedChunk chunk, Vector2 p)
    {
        for (int i = 0; i < chunk.plan.Count; i++)
        {
            YardScatter.PlannedItem item = chunk.plan[i];
            float radius;
            if (item.kind == "tree") radius = 0.9f;
            else if (item.kind == "boulder") radius = 0.65f;
            else if (item.kind == "bush") radius = 0.55f;
            else continue;
            if ((item.worldPos - p).sqrMagnitude < radius * radius * tile * tile) return false;
        }
        // Older saves and previously visited chunks can already contain campfires.
        for (int i = 0; i < YardCamp.ActiveCamps.Count; i++)
        {
            YardCamp camp = YardCamp.ActiveCamps[i];
            if (camp != null && ((Vector2)camp.transform.position - p).sqrMagnitude < tile * tile * 0.64f) return false;
        }
        for (int i = 0; i < chunk.animals.Count; i++)
        {
            YardSave.AnimalData other = chunk.animals[i];
            Vector2 o = new Vector2(other.homeX, other.homeY);
            if ((o - p).sqrMagnitude < tile * tile * 2.25f) return false;
        }
        return true;
    }

    void CheckAnimalRespawns()
    {
        animalRespawnCheck -= Time.deltaTime;
        if (animalRespawnCheck > 0f) return;
        animalRespawnCheck = 1f;
        foreach (var kvp in loadedChunks)
        {
            LoadedChunk chunk = kvp.Value;
            if (chunk.root == null) continue;
            foreach (YardSave.AnimalData s in chunk.animals)
            {
                if (!YardAnimal.ReadyToRespawn(s) || !RespawnSpotClear(s)) continue;
                ReviveAnimal(s);
                chunk.animalViews.RemoveAll(v => v == null || !v.Alive);
                chunk.animalViews.Add(YardAnimal.Create(this, chunk, s, tile));
            }
        }
    }

    static void RetireAnimals(LoadedChunk chunk)
    {
        foreach (YardAnimal animal in chunk.animalViews)
            if (animal != null) animal.Retire();
    }
}
