using UnityEngine;

// Natural water from the chunk world and biomes. Right-click the water when next
// to it to refill the water skins in the pack and hotbar.
public static class YardWater
{
    static TopDownWalker player;
    static YardPack cachedPack;
    static YardChest cachedChest;

    static bool IsWater(Vector2 world)
    {
        YardChunks chunks = YardChunks.Current;
        return chunks != null && chunks.IsDeepWater(world);
    }

    static Vector2 CursorPoint()
    {
        Camera cam = Camera.main;
        if (cam == null) return new Vector2(float.MaxValue, float.MaxValue);
        Vector3 world = cam.ScreenToWorldPoint(Input.mousePosition);
        return new Vector2(world.x, world.y);
    }

    // True if deep water lies within the refill range of the player's feet.
    static bool Near()
    {
        if (player == null) player = Object.FindObjectOfType<TopDownWalker>();
        if (player == null) return false;
        YardChunks chunks = YardChunks.Current;
        if (chunks == null || !chunks.UsesBiomes) return false;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        float range = Mathf.Max(0.2f, YardTuning.Current.consumables.waterRefillRangeTiles) * tile;
        Vector2 feet = player.Feet();
        if (IsWater(feet)) return true;
        // Walk outward in rings and stop at the first water found.
        const int rings = 4;
        const int around = 16;
        for (int ring = 1; ring <= rings; ring++)
        {
            float r = range * ring / rings;
            for (int i = 0; i < around; i++)
            {
                float a = i * Mathf.PI * 2f / around;
                if (IsWater(feet + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r)) return true;
            }
        }
        return false;
    }

    static bool ChestOpen()
    {
        if (cachedChest == null) cachedChest = Object.FindObjectOfType<YardChest>();
        return cachedChest != null && cachedChest.IsOpen;
    }

    // True if the cursor is on natural water and the player is next to water.
    public static bool UnderCursor()
    {
        if (Camera.main == null) return false;
        return IsWater(CursorPoint()) && Near();
    }

    // Same style as the old pond menu: unavailable actions are hidden.
    public static void OpenMenu()
    {
        if (!Near() || ChestOpen() || YardCamp.IsMoving || YardCamp.Opened() != null)
        {
            YardAct.Hide();
            return;
        }
        if (cachedPack == null) cachedPack = Object.FindObjectOfType<YardPack>();
        var choices = new System.Collections.Generic.List<YardAct.Choice>();
        if (cachedPack != null && cachedPack.HasRefillableWaterSkin())
            choices.Add(new YardAct.Choice { label = "Fill water skin", act = Fill });
        if (YardClean.Current != null && YardClean.Current.Value < YardClean.Current.Max - 0.01f)
            choices.Add(new YardAct.Choice { label = "Wash", act = Wash });
        if (choices.Count == 0)
        {
            YardAct.Hide();
            return;
        }
        YardAct.Show(Input.mousePosition, choices);
    }

    static void Fill()
    {
        if (!Near() || ChestOpen()) return;
        if (cachedPack == null) cachedPack = Object.FindObjectOfType<YardPack>();
        if (cachedPack != null) cachedPack.RefillWaterSkins();
    }

    static void Wash()
    {
        if (!Near() || ChestOpen()) return;
        if (YardClean.Current != null) YardClean.Current.Wash();
    }
}
