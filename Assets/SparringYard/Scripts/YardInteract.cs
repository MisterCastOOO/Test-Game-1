using UnityEngine;

// Central input priority for shared keys across merged cards:
// - Esc priority: drop picker -> held grid item -> moving campfire -> world map -> pause menu.
// - E priority: open container/campfire closes first; otherwise single nearest target across
//   campfire, chest, death bag, loot body, camp door/bed, and ground pickups.
public static class YardInteract
{
    static int escFrame = -1;
    static int eFrame = -1;

    // One E press is used by at most one interaction.
    public static void ConsumeE()
    {
        eFrame = Time.frameCount;
    }

    public static bool EConsumed
    {
        get { return eFrame == Time.frameCount; }
    }

    // True if a town crate, notice board, service NPC, trap or abandoned camp note
    // is in range and strictly closer to the player than myDist.
    public static bool HasCloserTownTarget(Vector2 playerPos, float myDist)
    {
        const float eps = 0.0001f;
        float d;
        if (YardNotoriety.TryNearestContainerDistance(playerPos, out d) && d + eps < myDist) return true;
        if (YardContracts.TryNearestBoardDistance(playerPos, out d) && d + eps < myDist) return true;
        if (YardTownServices.TryNearestServiceDistance(playerPos, out d) && d + eps < myDist) return true;
        if (YardTraps.TryNearestTrapDistance(playerPos, out d) && d + eps < myDist) return true;
        if (YardAbandonedCamps.TryNearestCampDistance(playerPos, out d) && d + eps < myDist) return true;
        return false;
    }

    public static void ConsumeEsc()
    {
        escFrame = Time.frameCount;
    }

    public static bool EscConsumed
    {
        get { return escFrame == Time.frameCount; }
    }

    public static bool BlocksWorldE
    {
        get
        {
            return YardPauseMenu.BlocksInput
                || YardWorldMap.BlocksInput
                || YardSkills.BlocksInput
                || YardDeath.InDeath
                || YardSleep.IsSleeping;
        }
    }

    // Returns true if another interactive E target (campfire, chest, death bag, loot body,
    // camp door/bed) is in interact range and strictly closer to the player than myDist.
    public static bool HasCloserTarget(Component self, Vector2 playerPos, float myDist)
    {
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        const float eps = 0.0001f;

        // Campfires
        for (int i = 0; i < YardCamp.ActiveCamps.Count; i++)
        {
            YardCamp c = YardCamp.ActiveCamps[i];
            if (c == null || c == self) continue;
            float d = Vector2.Distance(c.transform.position, playerPos);
            if (d <= tile * 1.35f && d + eps < myDist) return true;
        }

        // Chests
        foreach (YardChest ch in Object.FindObjectsOfType<YardChest>())
        {
            if (ch == null || ch == self) continue;
            float d = Vector2.Distance(ch.transform.position, playerPos);
            if (d <= tile * 1.35f && d + eps < myDist) return true;
        }

        // Death bags
        foreach (YardDeathBag bag in Object.FindObjectsOfType<YardDeathBag>())
        {
            if (bag == null || bag == self) continue;
            float d = Vector2.Distance(bag.transform.position, playerPos);
            if (d <= tile * 1.35f && d + eps < myDist) return true;
        }

        // Lootable enemy bodies
        foreach (YardLootBody body in Object.FindObjectsOfType<YardLootBody>())
        {
            if (body == null || body == self) continue;
            float range = tile * Mathf.Max(0.5f, YardTuning.Current.lootBodies.openRangeTiles);
            float d = Vector2.Distance(body.transform.position, playerPos);
            if (d <= range && d + eps < myDist) return true;
        }

        // Camp doors and beds
        YardBuild buildTarget = YardBuild.InteractTarget();
        if (buildTarget != null && buildTarget != self)
        {
            float d = Vector2.Distance(buildTarget.transform.position, playerPos);
            if (d + eps < myDist) return true;
        }

        if (HasCloserTownTarget(playerPos, myDist)) return true;

        return false;
    }
}
