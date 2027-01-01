using UnityEngine;

// Salvage worn gear into some of its materials.
// Shift + right-click a worn tool in the pack, hotbar or equipment to salvage it.
public partial class YardPack
{
    public static YardTuning.SalvageGroup SalvageTuning
    {
        get
        {
            if (YardTuning.Current.salvage == null) YardTuning.Current.salvage = new YardTuning.SalvageGroup();
            return YardTuning.Current.salvage;
        }
    }

    static bool SalvageModifier
    {
        get { return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift); }
    }

    public bool SalvageGridRightClick(YardGrid grid, int cx, int cy)
    {
        if (!SalvageTuning.enabled || !SalvageModifier) return false;
        if (!open || hand != null || grid == null || grid != packGrid) return false;
        YardGridItem item = grid.ItemAt(cx, cy);
        if (item == null || !YardDurability.IsTool(item.id)) return false;
        if (!YardDurability.Worn(item.id, item.durability))
        {
            YardHud.ShowMessage("Only worn gear can be salvaged.");
            return true;
        }
        string id = item.id;
        grid.Remove(item);
        GiveSalvage(id);
        Refresh();
        return true;
    }

    public bool SalvageSlotRightClick(string area, int index)
    {
        if (!SalvageTuning.enabled || !SalvageModifier) return false;
        if (!open || hand != null) return false;
        Stack item = GetSlot(area, index);
        if (item == null || !YardDurability.IsTool(item.id)) return false;
        if (!YardDurability.Worn(item.id, item.durability))
        {
            YardHud.ShowMessage("Only worn gear can be salvaged.");
            return true;
        }
        string id = item.id;
        SetSlot(area, index, null);
        GiveSalvage(id);
        Refresh();
        return true;
    }

    void GiveSalvage(string id)
    {
        YardTuning.SalvageGroup t = SalvageTuning;
        string material = id == "crudePick" || id == "pick" ? t.pickMaterialId : t.axeMaterialId;
        int count = Mathf.Max(1, id == "axe" || id == "pick" ? t.metalToolMaterials : t.crudeToolMaterials);
        int given = 0;
        for (int i = 0; i < count; i++)
            if (Give(material, 1)) given++;
        if (given < count)
        {
            TopDownWalker player = FindObjectOfType<TopDownWalker>();
            Vector2 feet = player != null ? player.Feet() : Vector2.zero;
            YardTwig.SpawnDropped(feet, material, count - given, -1, -1, null, Color.white);
        }
        YardHud.ShowMessage("Salvaged " + ItemName(id) + " into " + count + " " + ItemName(material) + (given < count ? " (some dropped on the ground)" : "") + ".");
    }
}
