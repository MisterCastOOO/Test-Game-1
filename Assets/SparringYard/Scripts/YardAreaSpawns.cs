using System;
using System.Collections.Generic;
using UnityEngine;

// Deterministic chunk populations chosen by biome, terrain and placed regions.
// Each loaded chunk owns its creatures; saved slots keep the same population across reloads.
public partial class YardChunks
{
    float areaSpawnTimer;

    static YardTuning.AreaSpawnsGroup SpawnTuning
    {
        get
        {
            YardTuning tuning = YardTuning.Current;
            if (tuning.areaSpawns == null) tuning.areaSpawns = new YardTuning.AreaSpawnsGroup();
            return tuning.areaSpawns;
        }
    }

    static bool IsPlacedSpawnArea(YardSpawnArea area)
    {
        return area == YardSpawnArea.Castle || area == YardSpawnArea.BanditGround || area == YardSpawnArea.WildArea;
    }

    static bool IsEnemyCreature(YardSpawnCreature c)
    {
        return c == YardSpawnCreature.Chaser || c == YardSpawnCreature.Fleer || c == YardSpawnCreature.Guard;
    }

    bool NearStart(Vector2 p, float radiusTiles)
    {
        float r = Mathf.Max(0f, radiusTiles) * tile;
        if (p.sqrMagnitude <= r * r) return true;
        if (YardCharacterData.hasStartingPoint)
            return (p - YardCharacterData.startingPoint).sqrMagnitude <= r * r;
        YardCharacterData.Choice ch = YardCharacterData.Active;
        if (ch != null)
        {
            YardCharacterData.SpawnAreaDef area = YardCharacterData.FindSpawnArea(ch.spawnAreaId);
            if (area != null && area.offsetTiles.sqrMagnitude > 0.01f)
                return (p - area.offsetTiles * tile).sqrMagnitude <= r * r;
        }
        return false;
    }

    // Towns and starting points are safe for the player.
    public bool SpawnAreaExcluded(Vector2 p, bool enemy)
    {
        YardTuning.AreaSpawnsGroup t = SpawnTuning;
        float start = enemy ? Mathf.Max(t.startClearanceTiles, t.enemyStartClearanceTiles) : t.startClearanceTiles;
        if (NearStart(p, start)) return true;
        float margin = Mathf.Max(0f, t.townClearanceTiles) * tile;

        if (UsesBiomes && (YardTuning.ForestOnly.worldPlacement || YardTuning.ForestOnly.generatedTowns))
        {
            List<YardSave.LocationData> locations = YardWorldGen.GetPlan(WorldSeed).locations;
            for (int i = 0; i < locations.Count; i++)
            {
                YardSave.LocationData loc = locations[i];
                if (loc.type != YardWorldGen.LocTown) continue;
                float r = loc.radius * tile + margin;
                if ((p - new Vector2(loc.x, loc.y) * tile).sqrMagnitude <= r * r) return true;
            }
        }

        YardRoutineTown town = YardRoutineTown.Current;
        if (town != null && town.Initialized)
        {
            float r = Mathf.Max(0f, t.npcTownRadiusTiles) * tile + margin;
            Vector2 origin = town.TownOrigin;
            if (YardTuning.Current.routines != null) origin.y -= YardTuning.Current.routines.npcFootOffsetTiles * tile;
            if ((p - origin).sqrMagnitude <= r * r) return true;
        }
        return false;
    }

    bool InsideSpawnLand(Vector2 p)
    {
        if (!UsesBiomes) return true;
        float m = Mathf.Max(0f, SpawnTuning.edgeClearanceTiles);
        float x = p.x / tile, y = p.y / tile;
        return x >= YardWorldBounds.LandMinTile + m && y >= YardWorldBounds.LandMinTile + m &&
               x < YardWorldBounds.LandMaxTile - m && y < YardWorldBounds.LandMaxTile - m;
    }

    bool TerrainSpawnArea(Vector2 p, out YardSpawnArea area)
    {
        area = YardSpawnArea.Forest;
        if (!InsideSpawnLand(p)) return false;
        YardTuning.AreaSpawnsGroup t = SpawnTuning;
        if (!UsesBiomes) return true;

        List<YardSave.LocationData> locations = YardTuning.ForestOnly.worldPlacement || YardTuning.ForestOnly.generatedTowns
            ? YardWorldGen.GetPlan(WorldSeed).locations : null;
        YardWorldGen.Sample s = YardWorldGen.At(WorldSeed, p.x / tile, p.y / tile);
        if (s.water > t.maxWater || s.shore > t.maxShore || s.Dominant == YardWorldGen.Biome.Water) return false;

        for (int i = 0; locations != null && i < locations.Count; i++)
        {
            YardSave.LocationData loc = locations[i];
            if (!YardTuning.ForestOnly.worldPlacement && loc.type != YardWorldGen.LocTown) continue;
            float dx = p.x / tile - loc.x, dy = p.y / tile - loc.y;
            if (dx * dx + dy * dy > loc.radius * loc.radius) continue;
            if (loc.type == YardWorldGen.LocTown) return false;
            if (loc.type == YardWorldGen.LocBanditGround) { area = YardSpawnArea.BanditGround; return true; }
            if (loc.type == YardWorldGen.LocCastle) { area = YardSpawnArea.Castle; return true; }
            if (loc.type == YardWorldGen.LocWildArea) { area = YardSpawnArea.WildArea; return true; }
        }

        if (YardTuning.ForestOnly.worldPlacement && YardWorldGen.GetPlan(WorldSeed).IsOnRoad(p.x / tile, p.y / tile))
        {
            area = YardSpawnArea.Road;
            return true;
        }
        if (s.shore >= t.shoreThreshold)
        {
            area = YardSpawnArea.Shore;
            return true;
        }
        switch (s.Dominant)
        {
            case YardWorldGen.Biome.DeepWoods: area = YardSpawnArea.DeepWoods; break;
            case YardWorldGen.Biome.Plains: area = YardSpawnArea.Plains; break;
            case YardWorldGen.Biome.Hills: area = YardSpawnArea.Hills; break;
            default: area = YardSpawnArea.Forest; break;
        }
        return true;
    }

    void LoadAreaSpawns(LoadedChunk chunk, YardSave.ChunkData saved)
    {
        YardTuning.AreaSpawnsGroup t = SpawnTuning;
        if (saved != null && saved.areaSpawnsPlanned)
        {
            if (saved.animals != null)
                foreach (YardSave.AnimalData a in saved.animals)
                    if (a != null) chunk.animals.Add(YardAnimal.Copy(a));
            if (saved.areaEnemies != null)
                foreach (YardSave.AreaEnemyData e in saved.areaEnemies)
                    if (e != null) chunk.areaEnemies.Add(e.Copy());
        }
        else
        {
            PlanAreaSpawns(chunk);
            // Preserve animals that were killed before this world's old chunk was upgraded.
            if (saved != null && saved.animals != null)
            {
                foreach (YardSave.AnimalData old in saved.animals)
                {
                    if (old == null || !old.dead || YardAnimal.ReadyToRespawn(old)) continue;
                    foreach (YardSave.AnimalData a in chunk.animals)
                    {
                        if (a.kind != old.kind || a.dead) continue;
                        a.dead = true;
                        a.diedAt = old.diedAt;
                        a.health = 0;
                        break;
                    }
                }
            }
        }

        int animalCap = Mathf.Clamp(t.maxAnimalsPerChunk, 0, 50);
        int enemyCap = Mathf.Clamp(t.maxEnemiesPerChunk, 0, 50);
        YardSpawnArea unused;
        chunk.animals.RemoveAll(a =>
            (a.kind != YardAnimal.Rabbit && a.kind != YardAnimal.Deer) ||
            SpawnAreaExcluded(new Vector2(a.homeX, a.homeY), false) ||
            SpawnAreaExcluded(new Vector2(a.x, a.y), false) ||
            !InsideSpawnLand(new Vector2(a.homeX, a.homeY)));
        chunk.areaEnemies.RemoveAll(e =>
            e.kind < (int)YardActorKind.Chaser || e.kind > (int)YardActorKind.Guard ||
            SpawnAreaExcluded(new Vector2(e.homeX, e.homeY), true) ||
            !TerrainSpawnArea(new Vector2(e.homeX, e.homeY), out unused));
        if (chunk.animals.Count > animalCap) chunk.animals.RemoveRange(animalCap, chunk.animals.Count - animalCap);
        if (chunk.areaEnemies.Count > enemyCap) chunk.areaEnemies.RemoveRange(enemyCap, chunk.areaEnemies.Count - enemyCap);

        var views = new List<YardAnimal>();
        foreach (YardSave.AnimalData a in chunk.animals)
        {
            if (YardAnimal.ReadyToRespawn(a) && RespawnSpotClear(a)) ReviveAnimal(a);
            if (!a.dead) views.Add(YardAnimal.Create(this, chunk, a, tile));
        }
        chunk.animalViews = views;
        SyncChunkEnemies(chunk);
    }

    void PlanAreaSpawns(LoadedChunk chunk)
    {
        YardTuning.AreaSpawnsGroup t = SpawnTuning;
        if (t.tables == null) return;
        if (UsesBiomes && !YardWorldBounds.IsLandChunk(chunk.coord.x, chunk.coord.y)) return;

        int cx = chunk.coord.x, cy = chunk.coord.y;
        float cw = ChunkWorld();
        var rng = new System.Random(YardScatter.ChunkSeed(unchecked(WorldSeed + 7301), cx, cy));
        int animalCap = Mathf.Clamp(t.maxAnimalsPerChunk, 0, 50);
        int enemyCap = Mathf.Clamp(t.maxEnemiesPerChunk, 0, 50);

        // Placed regions get their own rolls in the chunk containing their center.
        if (UsesBiomes && YardTuning.ForestOnly.worldPlacement)
        {
            foreach (YardSave.LocationData loc in YardWorldGen.GetPlan(WorldSeed).locations)
            {
                if (WorldToChunk(new Vector2(loc.x, loc.y) * tile) != chunk.coord) continue;
                YardSpawnArea area;
                if (loc.type == YardWorldGen.LocCastle) area = YardSpawnArea.Castle;
                else if (loc.type == YardWorldGen.LocBanditGround) area = YardSpawnArea.BanditGround;
                else if (loc.type == YardWorldGen.LocWildArea) area = YardSpawnArea.WildArea;
                else continue;
                YardTuning.AreaSpawnTable table = t.tables.Find(x => x != null && x.area == area);
                if (table == null) continue;
                int rolls = Mathf.Clamp(table.spawnRolls, 0, 100);
                for (int i = 0; i < rolls; i++)
                    RollAreaSpawn(chunk, table, loc, rng, animalCap, enemyCap);
            }
        }

        int sides = Mathf.Clamp(t.terrainSamplesPerSide, 1, 12);
        var counts = new int[Enum.GetValues(typeof(YardSpawnArea)).Length];
        for (int y = 0; y < sides; y++)
        for (int x = 0; x < sides; x++)
        {
            Vector2 p = new Vector2(
                (cx - 0.5f + (x + (float)rng.NextDouble()) / sides) * cw,
                (cy - 0.5f + (y + (float)rng.NextDouble()) / sides) * cw);
            YardSpawnArea area;
            if (TerrainSpawnArea(p, out area)) counts[(int)area]++;
        }

        foreach (YardTuning.AreaSpawnTable table in t.tables)
        {
            if (table == null || IsPlacedSpawnArea(table.area)) continue;
            int index = (int)table.area;
            if (index < 0 || index >= counts.Length || counts[index] == 0) continue;
            float expected = Mathf.Clamp(table.spawnRolls, 0, 100) * counts[index] / (float)(sides * sides);
            int rolls = Mathf.FloorToInt(expected);
            if (rng.NextDouble() < expected - rolls) rolls++;
            for (int i = 0; i < rolls; i++)
                RollAreaSpawn(chunk, table, null, rng, animalCap, enemyCap);
        }
    }

    void RollAreaSpawn(LoadedChunk chunk, YardTuning.AreaSpawnTable table, YardSave.LocationData loc,
        System.Random rng, int animalCap, int enemyCap)
    {
        YardTuning.AreaSpawnsGroup t = SpawnTuning;
        float chance = (float)rng.NextDouble();
        if (chance >= Mathf.Clamp01(table.spawnChance) || table.entries == null) return;

        float total = 0f;
        foreach (YardTuning.AreaSpawnEntry entry in table.entries)
            if (entry != null && entry.weight > 0f && Enum.IsDefined(typeof(YardSpawnCreature), entry.creature))
                total += entry.weight;
        if (total <= 0f) return;
        float pick = (float)rng.NextDouble() * total;
        YardSpawnCreature creature = YardSpawnCreature.Rabbit;
        bool selected = false;
        foreach (YardTuning.AreaSpawnEntry entry in table.entries)
        {
            if (entry == null || entry.weight <= 0f || !Enum.IsDefined(typeof(YardSpawnCreature), entry.creature)) continue;
            creature = entry.creature;
            selected = true;
            pick -= entry.weight;
            if (pick < 0f) break;
        }
        if (!selected) return;

        bool enemy = IsEnemyCreature(creature);
        if (enemy ? chunk.areaEnemies.Count >= enemyCap : chunk.animals.Count >= animalCap) return;

        float cw = ChunkWorld();
        float inset = Mathf.Clamp(t.chunkInsetTiles * tile, 0f, cw * 0.45f);
        int attempts = Mathf.Clamp(t.placementAttempts, 1, 200);
        for (int i = 0; i < attempts; i++)
        {
            Vector2 p;
            if (loc != null)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = Mathf.Sqrt((float)rng.NextDouble()) * loc.radius;
                p = new Vector2(loc.x + Mathf.Cos(angle) * radius, loc.y + Mathf.Sin(angle) * radius) * tile;
            }
            else
            {
                p = new Vector2(
                    chunk.coord.x * cw - cw * 0.5f + inset + (float)rng.NextDouble() * (cw - 2f * inset),
                    chunk.coord.y * cw - cw * 0.5f + inset + (float)rng.NextDouble() * (cw - 2f * inset));
            }

            if (WorldToChunk(p) != chunk.coord) continue;
            if (Mathf.Abs(p.x - chunk.coord.x * cw) > cw * 0.5f - inset ||
                Mathf.Abs(p.y - chunk.coord.y * cw) > cw * 0.5f - inset) continue;

            YardSpawnArea area;
            if (!TerrainSpawnArea(p, out area) || area != table.area) continue;
            if (SpawnAreaExcluded(p, enemy) || !AnimalSpotFree(chunk, p)) continue;

            float separation = Mathf.Max(0f, t.separationTiles) * tile;
            bool crowded = false;
            foreach (YardSave.AnimalData a in chunk.animals)
                if ((new Vector2(a.homeX, a.homeY) - p).sqrMagnitude < separation * separation) { crowded = true; break; }
            if (!crowded)
                foreach (YardSave.AreaEnemyData e in chunk.areaEnemies)
                    if ((new Vector2(e.homeX, e.homeY) - p).sqrMagnitude < separation * separation) { crowded = true; break; }
            if (crowded) continue;

            if (enemy)
            {
                YardActorKind kind = creature == YardSpawnCreature.Chaser ? YardActorKind.Chaser :
                    creature == YardSpawnCreature.Fleer ? YardActorKind.Fleer : YardActorKind.Guard;
                chunk.areaEnemies.Add(new YardSave.AreaEnemyData
                {
                    kind = (int)kind, x = p.x, y = p.y, homeX = p.x, homeY = p.y
                });
            }
            else
            {
                int kind = creature == YardSpawnCreature.Deer ? YardAnimal.Deer : YardAnimal.Rabbit;
                YardTuning.HuntingGroup h = YardAnimal.T;
                chunk.animals.Add(new YardSave.AnimalData
                {
                    id = chunk.animals.Count,
                    kind = kind,
                    x = p.x, y = p.y, homeX = p.x, homeY = p.y,
                    health = Mathf.Max(1, kind == YardAnimal.Deer ? h.deerHealth : h.rabbitHealth)
                });
            }
            return;
        }
    }

    void SyncChunkEnemies(LoadedChunk chunk)
    {
        if (chunk.root == null) return;
        LoadedChunk loaded;
        if (!loadedChunks.TryGetValue(chunk.coord, out loaded) || loaded != chunk) return;
        YardTuning.AreaSpawnsGroup t = SpawnTuning;
        if (player == null) player = UnityEngine.Object.FindObjectOfType<TopDownWalker>();

        foreach (YardSave.AreaEnemyData e in chunk.areaEnemies)
        {
            if (e.view != null)
            {
                if (e.view.Alive)
                {
                    e.x = e.view.transform.position.x;
                    e.y = e.view.transform.position.y;
                    e.health = e.view.Health;
                    continue;
                }
                e.view = null; // The dead enemy remains as a separately saved loot body.
                if (!e.dead)
                {
                    e.dead = true;
                    e.diedAt = YardAnimal.Now;
                }
            }

            if (e.dead)
            {
                if (t.enemyRespawnGameDays <= 0f || YardAnimal.Now - e.diedAt < t.enemyRespawnGameDays * 1440f)
                    continue;
            }

            Vector2 home = new Vector2(e.homeX, e.homeY);
            Vector2 p = e.dead ? home : new Vector2(e.x, e.y);
            YardSpawnArea area;
            if (SpawnAreaExcluded(p, true) || !TerrainSpawnArea(p, out area) || !IsChunkLoaded(p))
                p = home;
            if (SpawnAreaExcluded(p, true) || !TerrainSpawnArea(p, out area) || !IsChunkLoaded(p)) continue;
            float distance = Mathf.Max(0f, t.enemyPlayerDistanceTiles) * tile;
            if (player == null || (player.Feet() - p).sqrMagnitude < distance * distance) continue;

            YardActor actor = YardDebugBehaviorSpawn.Spawn((YardActorKind)e.kind, p);
            if (e.dead)
            {
                e.dead = false;
                e.diedAt = 0f;
                e.health = actor.maxHealth;
            }
            actor.AttachAreaSpawn(this, e);
            e.view = actor;
            e.x = p.x;
            e.y = p.y;
            e.health = actor.Health;
        }
    }

    void UpdateAreaSpawns()
    {
        areaSpawnTimer -= Time.deltaTime;
        if (areaSpawnTimer > 0f) return;
        areaSpawnTimer = Mathf.Max(0.1f, SpawnTuning.checkSeconds);
        ClearSafeAreaSpawns();
        foreach (var kvp in loadedChunks)
            SyncChunkEnemies(kvp.Value);
    }

    // The character's exact start or the NPC settlement may become known after the first chunks load.
    public void ClearSafeAreaSpawns()
    {
        foreach (var kvp in loadedChunks)
        {
            LoadedChunk chunk = kvp.Value;
            var removed = chunk.animals.FindAll(a =>
                SpawnAreaExcluded(new Vector2(a.homeX, a.homeY), false) ||
                (!a.dead && SpawnAreaExcluded(new Vector2(a.x, a.y), false)));
            if (removed.Count > 0)
            {
                foreach (YardAnimal view in chunk.animalViews)
                {
                    if (view != null && view.Alive && removed.Contains(view.State))
                    {
                        view.Retire();
                        view.gameObject.SetActive(false);
                        Destroy(view.gameObject);
                    }
                }
                chunk.animalViews.RemoveAll(v => v == null || !v.Alive);
                chunk.animals.RemoveAll(a => removed.Contains(a));
            }

            for (int i = chunk.areaEnemies.Count - 1; i >= 0; i--)
            {
                YardSave.AreaEnemyData e = chunk.areaEnemies[i];
                if (!SpawnAreaExcluded(new Vector2(e.homeX, e.homeY), true) &&
                    (e.dead || !SpawnAreaExcluded(new Vector2(e.x, e.y), true))) continue;
                if (e.view != null && e.view.Alive)
                {
                    e.view.gameObject.SetActive(false);
                    Destroy(e.view.gameObject);
                }
                e.view = null;
                chunk.areaEnemies.RemoveAt(i);
            }
        }
    }

    static void CaptureAreaEnemies(LoadedChunk chunk, YardSave.ChunkData data)
    {
        data.areaSpawnsPlanned = true;
        foreach (YardSave.AreaEnemyData e in chunk.areaEnemies)
        {
            if (e.view != null && e.view.Alive)
            {
                e.x = e.view.transform.position.x;
                e.y = e.view.transform.position.y;
                e.health = e.view.Health;
            }
            data.areaEnemies.Add(e.Copy());
        }
    }

    static void RetireAreaEnemies(LoadedChunk chunk)
    {
        foreach (YardSave.AreaEnemyData e in chunk.areaEnemies)
        {
            if (e.view != null && e.view.Alive)
            {
                e.x = e.view.transform.position.x;
                e.y = e.view.transform.position.y;
                e.health = e.view.Health;
                e.view.gameObject.SetActive(false);
                Destroy(e.view.gameObject);
            }
            e.view = null;
        }
    }

    public bool AreaEnemyCanMove(Vector2 from, Vector2 to)
    {
        if (!IsChunkLoaded(to) || !InsideSpawnLand(to)) return false;
        if (SpawnAreaExcluded(to, true)) return false;
        if (IsDeepWater(to) && !IsDeepWater(from)) return false;
        return true;
    }
}
