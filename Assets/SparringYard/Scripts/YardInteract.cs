using UnityEngine;

// Central input priority for shared keys across merged cards:
// - Esc priority: drop picker -> held grid item -> moving campfire -> world map -> pause menu.
// - E priority: open container/campfire closes first; otherwise single nearest target across
//   campfire, chest, death bag, loot body, camp door/bed, and ground pickups.
public static class YardInteract
{
    static int escFrame = -1;
    public enum EKind { None, ClosedWindow, Crate, Board, Service, Camp, Chest, DeathBag, Loot, Build, Pickup, Trap, CampNote }

    static int eFrame = -1;
    static int resolvedFrame = -1;
    static EKind eOwner = EKind.None;
    static Component eTarget;
    static bool eUsed;

    // The selected handler marks its action as done. The press itself is already consumed.
    public static void ConsumeE()
    {
        eFrame = Time.frameCount;
        eUsed = true;
    }

    // Shared flag set before any handler runs. True for every handler except the one
    // target chosen by ResolveE, which may act once this frame.
    public static bool EConsumedFor(EKind kind, Component self = null)
    {
        ResolveE();
        if (eFrame != Time.frameCount) return !Input.GetKeyDown(KeyCode.E);
        return eUsed || eOwner != kind || (eTarget != null && self != null && eTarget != self);
    }

    public static void ResolveE()
    {
        if (resolvedFrame == Time.frameCount) return;
        if (!Input.GetKeyDown(KeyCode.E)) return;
        resolvedFrame = Time.frameCount;
        eFrame = Time.frameCount;
        eOwner = EKind.None;
        eTarget = null;
        eUsed = false;

        // An open town window has priority over everything else. E only closes it.
        YardTownServices services = YardTownServices.Current;
        YardContracts contracts = YardContracts.Current;
        bool serviceOpen = services != null && services.IsWindowOpen;
        bool boardOpen = contracts != null && contracts.IsWindowOpen;
        if (serviceOpen || boardOpen)
        {
            eOwner = EKind.ClosedWindow;
            eUsed = true;
            if (serviceOpen) services.CloseWindow();
            if (boardOpen) contracts.CloseWindow();
            return;
        }

        if (BlocksWorldE) { eUsed = true; return; }

        YardLootBody openLoot = YardLootBody.Opened();
        if (openLoot != null) { Select(EKind.Loot, openLoot); return; }
        YardDeathBag openBag = YardDeathBag.Opened();
        if (openBag != null) { Select(EKind.DeathBag, openBag); return; }
        YardChest relevantChest = YardChest.Relevant();
        if (relevantChest != null && YardChest.AnyBusy()) { Select(EKind.Chest, relevantChest); return; }
        YardCamp openCamp = YardCamp.Opened();
        if (openCamp != null) { Select(EKind.Camp, null); return; }

        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        if (player == null) return;
        Vector2 feet = player.Feet();
        Vector2 center = player.transform.position;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        float best = float.MaxValue;

        // Consider only strictly closer targets, so ties are decided by this fixed order.
        // The town crate is considered last so a tie never causes an accidental theft.
        float d;
        if (YardContracts.TryNearestBoardDistance(feet, out d)) Consider(EKind.Board, null, d, ref best);
        if (YardTownServices.TryNearestServiceDistance(feet, out d)) Consider(EKind.Service, null, d, ref best);

        foreach (YardCamp c in YardCamp.ActiveCamps)
        {
            if (c == null) continue;
            d = Vector2.Distance(feet, c.transform.position);
            if (d <= tile * 1.35f) Consider(EKind.Camp, null, d, ref best);
        }
        foreach (YardChest c in Object.FindObjectsOfType<YardChest>())
        {
            if (c == null) continue;
            if (Vector2.Distance(center, c.transform.position) <= tile * 1.25f)
                Consider(EKind.Chest, c, Vector2.Distance(feet, c.transform.position), ref best);
        }
        foreach (YardDeathBag c in Object.FindObjectsOfType<YardDeathBag>())
        {
            if (c == null) continue;
            d = Vector2.Distance(feet, c.transform.position);
            if (d <= tile * 1.35f) Consider(EKind.DeathBag, c, d, ref best);
        }
        foreach (YardLootBody c in Object.FindObjectsOfType<YardLootBody>())
        {
            if (c == null) continue;
            float range = tile * Mathf.Max(0.5f, YardTuning.Current.lootBodies.openRangeTiles);
            if (Vector2.Distance(center, c.transform.position) <= range)
                Consider(EKind.Loot, c, Vector2.Distance(feet, c.transform.position), ref best);
        }
        YardBuild build = YardBuild.InteractTarget();
        if (build != null) Consider(EKind.Build, build, Vector2.Distance(feet, build.transform.position), ref best);
        if (YardTraps.TryNearestTrapDistance(feet, out d)) Consider(EKind.Trap, null, d, ref best);
        if (YardAbandonedCamps.TryNearestCampDistance(feet, out d)) Consider(EKind.CampNote, null, d, ref best);
        foreach (YardStone c in YardSolids.Stones)
        {
            if (c == null || c.Taken) continue;
            if (Vector2.Distance(center, c.transform.position) <= tile * 1.15f)
                Consider(EKind.Pickup, c, Vector2.Distance(feet, c.transform.position), ref best);
        }
        if (YardNotoriety.TryNearestContainerDistance(feet, out d)) Consider(EKind.Crate, null, d, ref best);
    }

    static void Consider(EKind kind, Component target, float d, ref float best)
    {
        if (d >= best) return;
        best = d;
        Select(kind, target);
    }

    static void Select(EKind kind, Component target)
    {
        eOwner = kind;
        eTarget = target;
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

// Resolves the E key before any interaction handler runs.
[DefaultExecutionOrder(-10000)]
public class YardInteractResolver : MonoBehaviour
{
    static YardInteractResolver current;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (current != null) return;
        var go = new GameObject("YardInteractResolver");
        DontDestroyOnLoad(go);
        current = go.AddComponent<YardInteractResolver>();
    }

    void Update() { YardInteract.ResolveE(); }
}
