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

    int craftCount;
    int craftScroll;
    float craftAreaHeight = 190f;
    float craftAreaWidth;
    Text craftScrollLabel;

    float CraftLineHeight(int line, int columns, float baseHeight)
    {
        if (!YardCozyArt.UiEnabled || cozyTallRows.Count == 0) return baseHeight;
        for (int c = 0; c < columns; c++)
        {
            int i = line * columns + c;
            if (i >= 0 && i < rows.Count && cozyTallRows.Contains(rows[i]))
                return Mathf.Max(baseHeight, 44f);
        }
        return baseHeight;
    }

    int CozyVisibleLines(int first, int total, int columns, float available, float baseHeight)
    {
        int count = 0;
        float used = 0f;
        for (int l = first; l < total; l++)
        {
            used += CraftLineHeight(l, columns, baseHeight) + 4f;
            if (used > available + 0.001f) break;
            count++;
        }
        return count;
    }

    void WrapCraftRows(int n)
    {
        craftCount = n;
        LayoutCraftRows(false);
    }

    void LayoutCraftRows(bool input)
    {
        YardTuning.GridInventoryGroup g = YardTuning.Current.gridInventory;
        int columns = Mathf.Max(1, g.craftColumns);
        float width = craftAreaWidth > 0f ? Mathf.Min(CraftAreaWidth(), craftAreaWidth) : CraftAreaWidth();
        float columnWidth = Mathf.Max(0f, (width - (columns - 1) * 8f) / columns);
        float rowHeight = Mathf.Max(1f, g.craftRowHeight);
        float pitch = rowHeight + 4f;
        const float start = 40f;
        rootRt.sizeDelta = new Vector2(width, craftAreaHeight);

        int visible = Mathf.Max(0, Mathf.FloorToInt((craftAreaHeight - start + 4f) / pitch));
        int total = (craftCount + columns - 1) / columns;
        int maxScroll = Mathf.Max(0, total - visible);
        // Cozy UI positions rows and sets the scroll limit from the sum of each row's actual height.
        bool variableRows = craftCount > 0 && YardCozyArt.UiEnabled;
        float available = craftAreaHeight - start + 4f;
        if (variableRows)
        {
            maxScroll = total;
            float used = 0f;
            for (int l = total - 1; l >= 0; l--)
            {
                used += CraftLineHeight(l, columns, rowHeight) + 4f;
                if (used > available + 0.001f) break;
                maxScroll = l;
            }
        }
        if (input && maxScroll > 0)
        {
            float wheel = Input.mouseScrollDelta.y;
            Vector2 local;
            if (Mathf.Abs(wheel) > 0.01f &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRt, Input.mousePosition, null, out local))
            {
                Rect bounds = rootRt.rect;
                if (local.x >= bounds.x && local.x <= bounds.x + bounds.width &&
                    local.y >= bounds.y && local.y <= bounds.y + bounds.height)
                    craftScroll += wheel < 0f ? 1 : -1;
            }
        }
        craftScroll = Mathf.Clamp(craftScroll, 0, maxScroll);
        if (variableRows) visible = CozyVisibleLines(craftScroll, total, columns, available, rowHeight);

        for (int i = 0; i < rows.Count; i++)
        {
            GameObject row = rows[i];
            if (craftCount == 0)
            {
                var empty = row.GetComponent<RectTransform>();
                empty.sizeDelta = new Vector2(Mathf.Max(0f, Mathf.Min(360f, width - 16f)), 28f);
                continue;
            }
            int line = i / columns - craftScroll;
            bool visibleRow = line >= 0 && line < visible;
            if (row.activeSelf != visibleRow) row.SetActive(visibleRow);
            if (!visibleRow) continue;
            var rt = row.GetComponent<RectTransform>();
            float offset = line * pitch;
            float thisHeight = rowHeight;
            if (variableRows)
            {
                offset = 0f;
                for (int l = 0; l < line; l++)
                    offset += CraftLineHeight(craftScroll + l, columns, rowHeight) + 4f;
                thisHeight = CraftLineHeight(craftScroll + line, columns, rowHeight);
            }
            rt.anchoredPosition = new Vector2((i % columns) * (columnWidth + 8f), -start - offset);
            rt.sizeDelta = new Vector2(columnWidth, thisHeight);
            FitCraftIngredientText(row, columnWidth);
        }

        if (craftScrollLabel != null)
        {
            bool scrolling = maxScroll > 0;
            if (craftScrollLabel.gameObject.activeSelf != scrolling) craftScrollLabel.gameObject.SetActive(scrolling);
            if (scrolling)
            {
                string text = "Scroll: rows " + (craftScroll + 1) + "-" + Mathf.Min(total, craftScroll + visible) + " of " + total;
                if (craftScrollLabel.text != text) craftScrollLabel.text = text;
            }
        }
    }
    void FitCraftIngredientText(GameObject row, float columnWidth)
    {
        if (row == null || !YardCozyArt.UiEnabled) return;
        Transform costTf = row.transform.Find("Cost");
        if (costTf == null) return;
        Text cost = costTf.GetComponent<Text>();
        if (cost == null) return;
        RectTransform crt = cost.rectTransform;
        float left = crt.anchoredPosition.x;
        float avail = Mathf.Max(8f, columnWidth - left - 6f);
        cost.horizontalOverflow = HorizontalWrapMode.Wrap;
        cost.verticalOverflow = VerticalWrapMode.Overflow;
        if (crt.sizeDelta.x > avail + 0.5f || crt.sizeDelta.x < avail - 0.5f)
            crt.sizeDelta = new Vector2(avail, Mathf.Max(crt.sizeDelta.y, 24f));
        float needed = cost.preferredHeight;
        if (needed > crt.sizeDelta.y + 0.5f)
        {
            crt.sizeDelta = new Vector2(avail, needed + 2f);
            float bottom = -crt.anchoredPosition.y + needed + 4f;
            if (bottom > row.GetComponent<RectTransform>().sizeDelta.y)
            {
                row.GetComponent<RectTransform>().sizeDelta = new Vector2(columnWidth, bottom);
                cozyTallRows.Add(row);
            }
        }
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
