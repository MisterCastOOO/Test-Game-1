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

    readonly Dictionary<GameObject, float> craftRowHeights = new Dictionary<GameObject, float>();
    float craftContentHeight;

    float CraftLineHeight(int line, int columns, float baseHeight)
    {
        if (!YardCozyArt.UiEnabled) return baseHeight;
        float height = baseHeight;
        for (int c = 0; c < columns; c++)
        {
            int i = line * columns + c;
            float measured;
            if (i >= 0 && i < rows.Count && rows[i] != null && craftRowHeights.TryGetValue(rows[i], out measured))
                height = Mathf.Max(height, measured);
        }
        return height;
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
            // Measure every button, including hidden ones, before computing positions and the scroll range.
            craftRowHeights.Clear();
            for (int i = 0; i < rows.Count && i < craftCount; i++)
                craftRowHeights[rows[i]] = FitCraftIngredientText(rows[i], columnWidth, rowHeight);
            craftContentHeight = 0f;
            for (int l = 0; l < total; l++)
                craftContentHeight += CraftLineHeight(l, columns, rowHeight) + (l > 0 ? 4f : 0f);


            maxScroll = total;
            float used = 0f;
            for (int l = total - 1; l >= 0; l--)
            {
                used += CraftLineHeight(l, columns, rowHeight) + 4f;
                if (used > available + 0.001f) break;
                maxScroll = l;
            }
            if (craftContentHeight <= available - 4f + 0.001f) maxScroll = 0;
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
    static float MeasureCraftText(Text text, float width)
    {
        RectTransform rt = text.rectTransform;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        rt.sizeDelta = new Vector2(Mathf.Max(1f, width), rt.sizeDelta.y);
        float measured = text.preferredHeight;
        if (measured <= 0f && !string.IsNullOrEmpty(text.text))
        {
            int lines = Mathf.Max(1, Mathf.CeilToInt(CraftTextWidth(text.text, text.fontSize) / Mathf.Max(1f, width)));
            measured = lines * Mathf.Ceil(text.fontSize * 1.3f);
        }
        return Mathf.Ceil(measured);
    }

    float FitCraftIngredientText(GameObject row, float columnWidth, float baseHeight)
    {
        if (row == null) return baseHeight;
        Transform costTf = row.transform.Find("Cost");
        Transform nameTf = row.transform.Find("RecipeName");
        if (costTf == null || nameTf == null) return baseHeight;
        Text cost = costTf.GetComponent<Text>();
        Text name = nameTf.GetComponent<Text>();
        if (cost == null || name == null) return baseHeight;

        RectTransform crt = cost.rectTransform;
        RectTransform nrt = name.rectTransform;
        row.GetComponent<RectTransform>().sizeDelta = new Vector2(columnWidth, baseHeight);
        float right = row.transform.Find("StationBadge") != null ? 36f : 8f;
        const float left = 34f;
        const float gap = 8f;
        float full = Mathf.Max(1f, columnWidth - left - right);
        float nameWidth = Mathf.Ceil(name.preferredWidth);
        float costWidth = Mathf.Ceil(cost.preferredWidth);
        if (nameWidth <= 0f) nameWidth = CraftTextWidth(name.text, name.fontSize);
        if (costWidth <= 0f) costWidth = CraftTextWidth(cost.text, cost.fontSize);

        if (nameWidth + 2f + gap + costWidth + 2f <= full)
        {
            float nw = nameWidth + 2f;
            float cw = Mathf.Max(1f, full - nw - gap);
            float nh = MeasureCraftText(name, nw);
            float ch = MeasureCraftText(cost, cw);
            float height = Mathf.Max(baseHeight, Mathf.Max(nh, ch) + 6f);
            name.alignment = cost.alignment = TextAnchor.MiddleLeft;
            nrt.anchoredPosition = new Vector2(left, -3f);
            nrt.sizeDelta = new Vector2(nw, height - 6f);
            crt.anchoredPosition = new Vector2(left + nw + gap, -3f);
            crt.sizeDelta = new Vector2(cw, height - 6f);
            return height;
        }

        // Stack the name and ingredients beside the icon, and size the button to both wrapped texts.
        float nameHeight = MeasureCraftText(name, full);
        float costHeight = MeasureCraftText(cost, full);
        const float top = 3f;
        const float spacing = 2f;
        name.alignment = cost.alignment = TextAnchor.UpperLeft;
        nrt.anchoredPosition = new Vector2(left, -top);
        nrt.sizeDelta = new Vector2(full, nameHeight);
        crt.anchoredPosition = new Vector2(left, -(top + nameHeight + spacing));
        crt.sizeDelta = new Vector2(full, costHeight);
        return Mathf.Max(baseHeight, Mathf.Ceil(top + nameHeight + spacing + costHeight + 4f));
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
