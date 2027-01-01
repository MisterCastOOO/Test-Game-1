using UnityEngine;

// Central input priority for shared keys across merged cards:
// - Esc priority: drop picker -> held grid item -> moving campfire -> world map -> pause menu.
// - E priority: open container/campfire closes first; otherwise single nearest target across
//   campfire, chest, death bag, loot body, camp door/bed, and ground pickups.
public static class YardInteract
{
    static int escFrame = -1;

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

        return false;
    }
}
