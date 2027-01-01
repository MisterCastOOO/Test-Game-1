using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Shared durability rules. Stored values are remaining successful hits.
// -1 (or 0, as in an older save without this field) means full durability.
public static class YardDurability
{
    public static bool IsTool(string id)
    {
        return id == "axe" || id == "pick" || id == "crudeAxe" || id == "crudePick";
    }

    public static int Max(string id)
    {
        YardTuning.DurabilityGroup t = YardTuning.Current.durability;
        if (id == "axe") return Mathf.Max(1, t.axeDurability);
        if (id == "pick") return Mathf.Max(1, t.pickaxeDurability);
        if (id == "crudeAxe") return Mathf.Max(1, t.crudeAxeDurability);
        if (id == "crudePick") return Mathf.Max(1, t.crudePickaxeDurability);
        return 0;
    }

    public static int Remaining(string id, int durability)
    {
        int max = Max(id);
        if (max <= 0) return 0;
        return durability <= 0 ? max : Mathf.Min(durability, max);
    }

    public static bool Worn(string id, int durability)
    {
        return IsTool(id) && Remaining(id, durability) < Max(id);
    }

    public static string Describe(string id, string name, int durability)
    {
        if (!IsTool(id) || string.IsNullOrEmpty(name)) return name;
        return name + "\nDurability: " + Remaining(id, durability) + " / " + Max(id);
    }

    // A small bar along the bottom of a slot, matching the water skin bar.
    public static void PaintBar(Transform slot, string id, int durability)
    {
        if (slot == null) return;
        Transform existing = slot.Find("DurabilityBar");
        bool show = false;
        float fraction = 1f;
        if (IsTool(id))
        {
            int max = Max(id);
            int left = Remaining(id, durability);
            fraction = left / (float)max;
            show = true;
        }
        if (!show)
        {
            if (existing != null) existing.gameObject.SetActive(false);
            return;
        }

        if (existing == null)
        {
            var back = new GameObject("DurabilityBar");
            back.transform.SetParent(slot, false);
            var bg = back.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.07f, 0.10f, 0.9f);
            bg.raycastTarget = false;
            var fill = new GameObject("Fill");
            fill.transform.SetParent(back.transform, false);
            var image = fill.AddComponent<Image>();
            image.raycastTarget = false;
            existing = back.transform;
        }

        YardTuning.DurabilityGroup t = YardTuning.Current.durability;
        var rt = (RectTransform)existing;
        rt.anchorMin = new Vector2(t.barInsetFraction, t.barBottomFraction);
        rt.anchorMax = new Vector2(1f - t.barInsetFraction, t.barTopFraction);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        Transform bar = existing.Find("Fill");
        var br = (RectTransform)bar;
        br.anchorMin = Vector2.zero;
        br.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
        br.offsetMin = Vector2.zero;
        br.offsetMax = Vector2.zero;
        Color color = fraction >= t.barGreenFraction ? t.barGreenColor
            : fraction >= t.barYellowFraction ? t.barYellowColor
            : t.barRedColor;
        bar.GetComponent<Image>().color = color;
        existing.gameObject.SetActive(true);
    }
}

public class YardRepairChoice
{
    internal object tool;
    public string id;
    public string location;
    public int remaining;
    public int max;
}

public partial class YardPack
{
    // Used only during a synchronous transfer into Give, which keeps its original signature.
    int givingDurability = -1;
    int movingDurability = -1;
    Text brokenMessage;
    float brokenUntil;

    public int HeldDurability { get { return hand == null ? -1 : hand.durability; } }

    public bool GiveDurable(string id, int count, int durability, int fill = -1)
    {
        int previous = givingDurability;
        givingDurability = YardDurability.IsTool(id) ? durability : -1;
        bool given = Give(id, count, fill);
        givingDurability = previous;
        return given;
    }

    bool MoveToTopDurable(string id, int count, string skipArea, int skipIndex, int durability, int fill = -1)
    {
        int previous = movingDurability;
        movingDurability = YardDurability.IsTool(id) ? durability : -1;
        bool moved = MoveToTop(id, count, skipArea, skipIndex, fill);
        movingDurability = previous;
        return moved;
    }

    public void SetHeldDurable(string id, int count, int durability)
    {
        SetHeld(id, count);
        if (hand != null && hand.id == id)
        {
            hand.durability = YardDurability.IsTool(id) ? durability : -1;
            Refresh();
        }
    }

    // Wear only the tool in the selected hotbar slot.
    public void WearSelectedTool(string id)
    {
        if (selectedHot < 0 || selectedHot >= hot.Length) return;
        Stack tool = hot[selectedHot];
        if (tool == null || tool.id != id || !YardDurability.IsTool(id)) return;

        int loss = Mathf.Max(1, YardTuning.Current.durability.wearPerHit);
        int left = YardDurability.Remaining(id, tool.durability) - loss;
        if (left > 0) tool.durability = left;
        else
        {
            hot[selectedHot] = null;
            ShowBroken(ItemName(id));
        }
        Refresh();
    }

    void ShowBroken(string itemName)
    {
        if (brokenMessage == null && tip != null)
        {
            Transform canvas = tip.rectTransform.parent;
            brokenMessage = MakeText("BrokenTool", canvas, "", YardTuning.Current.durability.messageFontSize, TextAnchor.MiddleCenter);
            var rt = brokenMessage.rectTransform;
            rt.anchorMin = new Vector2(0.5f, YardTuning.Current.durability.messageHeight);
            rt.anchorMax = rt.anchorMin;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(900f, 48f);
            brokenMessage.raycastTarget = false;
            var outline = brokenMessage.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(2f, -2f);
        }
        if (brokenMessage == null) return;
        brokenMessage.text = "Your " + itemName.ToLowerInvariant() + " broke.";
        brokenMessage.gameObject.SetActive(true);
        brokenUntil = Time.unscaledTime + YardTuning.Current.durability.messageSeconds;
    }

    void TickBrokenMessage()
    {
        if (brokenMessage != null && brokenMessage.gameObject.activeSelf && Time.unscaledTime >= brokenUntil)
            brokenMessage.gameObject.SetActive(false);
    }

    public bool PaintItemDurable(string id, Image icon, Text mark, int durability, int fill = -1)
    {
        bool painted = PaintItem(id, icon, mark, fill);
        if (icon != null) YardDurability.PaintBar(icon.transform.parent, painted ? id : null, durability);
        return painted;
    }

    public void ShowItemDurable(string id, int durability, RectTransform slot)
    {
        string name = ItemName(id);
        ShowName(YardDurability.Describe(id, name, durability), slot);
    }

    public List<YardRepairChoice> WornTools()
    {
        var result = new List<YardRepairChoice>();
        for (int i = 0; i < hot.Length; i++) AddRepair(result, hot[i], "Hotbar " + (i + 1));
        for (int i = 0; i < bag.Length; i++) AddRepair(result, bag[i], "Pack " + (i + 1));
        AddRepair(result, weapon, "Weapon");
        return result;
    }

    void AddRepair(List<YardRepairChoice> result, Stack stack, string location)
    {
        if (stack == null || stack.count <= 0 || !YardDurability.Worn(stack.id, stack.durability)) return;
        result.Add(new YardRepairChoice
        {
            tool = stack,
            id = stack.id,
            location = location,
            remaining = YardDurability.Remaining(stack.id, stack.durability),
            max = YardDurability.Max(stack.id)
        });
    }

    public bool RepairTool(YardRepairChoice choice)
    {
        if (choice == null || choice.tool == null || hand != null || !YardWorkbench.PlayerNear()) return false;
        Stack tool = choice.tool as Stack;
        if (tool == null || tool.id != choice.id || !YardDurability.Worn(tool.id, tool.durability)) return false;

        bool carried = weapon == tool;
        for (int i = 0; i < hot.Length; i++) if (hot[i] == tool) carried = true;
        for (int i = 0; i < bag.Length; i++) if (bag[i] == tool) carried = true;
        if (!carried) return false;

        int stones = Mathf.Max(0, YardTuning.Current.durability.repairStones);
        int thatch = Mathf.Max(0, YardTuning.Current.durability.repairThatch);
        if (Count("stone") < stones || Count("thatch") < thatch) return false;

        Consume("stone", stones);
        Consume("thatch", thatch);
        tool.durability = -1;
        Refresh();
        return true;
    }
}
