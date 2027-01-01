using UnityEngine;

// Armor (card/armor). Armor worn in the equipment slots (head, chest, hands, legs, feet)
// reduces combat damage. Each piece has its own reduction in YardTuning (Armor group).
// The reductions add up, capped by maxTotalReductionPercent. Blocking is applied first,
// then armor reduces whatever damage is left. Hunger and thirst damage is not reduced.
public static class YardArmor
{
    static readonly YardEquipSlot[] ArmorSlots =
    {
        YardEquipSlot.Head, YardEquipSlot.Chest, YardEquipSlot.Hands, YardEquipSlot.Legs, YardEquipSlot.Feet
    };

    static YardTuning.ArmorGroup T { get { return YardTuning.Current.armor; } }

    // Damage reduction of one armor item, in percent. 0 if the item is not armor.
    public static float ReductionPercent(string id)
    {
        if (string.IsNullOrEmpty(id)) return 0f;
        switch (id)
        {
            case "mail": return T.mailReductionPercent;
            case "leatherArmor": return T.leatherArmorReductionPercent;
            case "leatherCap": return T.leatherCapReductionPercent;
            case "leatherGloves": return T.leatherGlovesReductionPercent;
            case "leatherPants": return T.leatherPantsReductionPercent;
            case "leatherBoots": return T.leatherBootsReductionPercent;
        }
        return 0f;
    }

    public static bool IsArmor(string id)
    {
        return ReductionPercent(id) > 0f;
    }

    // Total reduction from everything currently worn, in percent.
    public static float WornReductionPercent()
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null) return 0f;
        float total = 0f;
        foreach (YardEquipSlot slot in ArmorSlots)
            total += Mathf.Max(0f, ReductionPercent(pack.EquippedId(slot)));
        return Mathf.Clamp(total, 0f, Mathf.Clamp(T.maxTotalReductionPercent, 0f, 100f));
    }

    // Called from the player's combat hit, after blocking.
    public static int ReduceDamage(int amount)
    {
        if (amount <= 0) return amount;
        float reduction = WornReductionPercent();
        if (reduction <= 0f) return amount;
        int reduced = Mathf.RoundToInt(amount * (1f - reduction / 100f));
        // Armor never turns a hit into nothing unless the reduction is 100%.
        if (reduced <= 0 && reduction < 100f) reduced = 1;
        return Mathf.Clamp(reduced, 0, amount);
    }
}
