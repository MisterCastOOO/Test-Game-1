using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public partial class YardCraft
{
    List<YardRepairChoice> AvailableRepairs(YardPack pack)
    {
        var result = new List<YardRepairChoice>();
        if (!YardWorkbench.PlayerNear()) return result;
        YardTuning.DurabilityGroup t = YardTuning.Current.durability;
        if (pack.Count("stone") < Mathf.Max(0, t.repairStones)) return result;
        if (pack.Count("thatch") < Mathf.Max(0, t.repairThatch)) return result;
        return pack.WornTools();
    }

    string RepairSignature(YardPack pack)
    {
        var parts = new List<string>();
        foreach (YardRepairChoice choice in AvailableRepairs(pack))
            parts.Add(choice.id + ":" + choice.location + ":" + choice.remaining + ":" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(choice.tool));
        YardTuning.DurabilityGroup t = YardTuning.Current.durability;
        parts.Add(t.repairStones + "," + t.repairThatch);
        return "|" + string.Join("|", parts);
    }

    int AddRepairRows(YardPack pack, int n)
    {
        YardTuning.DurabilityGroup t = YardTuning.Current.durability;
        foreach (YardRepairChoice choice in AvailableRepairs(pack))
        {
            var r = new Recipe
            {
                id = choice.id,
                needs = new[] { "stone", "thatch" },
                counts = new[] { Mathf.Max(0, t.repairStones), Mathf.Max(0, t.repairThatch) },
                repair = choice
            };
            rows.Add(BuildRow(pack, r, -1, n));
            n++;
        }
        return n;
    }

    public void MakeRepair(YardRepairChoice choice)
    {
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null || pack.Holding || !YardWorkbench.PlayerNear()) return;
        if (pack.RepairTool(choice)) shown = "";
    }

    void WrapCraftRows(int n)
    {
        int columns = Mathf.Max(1, YardTuning.Current.gridInventory.craftColumns);
        if (n <= columns) return;
        int visibleRows = (n + columns - 1) / columns;
        int index = 0;
        foreach (GameObject row in rows)
        {
            if (index >= n) break;
            var rt = row.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2((index % columns) * CraftColumnPitch(), -32f - (index / columns) * (YardTuning.Current.gridInventory.craftRowHeight + 4f));
            index++;
        }
        rootRt.sizeDelta = new Vector2(CraftAreaWidth(), 36f + visibleRows * (YardTuning.Current.gridInventory.craftRowHeight + 4f));
    }
}

public class YardRepairClick : MonoBehaviour, IPointerClickHandler
{
    public YardRepairChoice choice;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        YardCraft craft = Object.FindObjectOfType<YardCraft>();
        if (craft != null) craft.MakeRepair(choice);
    }
}
