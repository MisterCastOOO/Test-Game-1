using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Keeps the inventory and any open container side by side inside the screen.
public static class YardWindowFit
{
    static readonly List<RectTransform> sides = new List<RectTransform>();

    public static void Register(RectTransform side)
    {
        sides.RemoveAll(s => s == null);
        if (side != null && !sides.Contains(side)) sides.Add(side);
    }

    public static void Apply(YardPack pack)
    {
        if (pack == null || pack.PanelRoot == null) return;
        RectTransform p = pack.PanelRoot;
        YardTuning.GridInventoryGroup g = YardTuning.Current.gridInventory;
        YardTuning.QaFixesGroup q = YardTuning.Current.qaFixes;
        float sw = Screen.width;
        float sh = Screen.height;
        if (sw <= 0f || sh <= 0f) return;

        float scale = 1f;
        float left = g.windowLeft;
        float top = g.windowTop;
        RectTransform side = null;
        for (int i = 0; i < sides.Count; i++)
        {
            RectTransform s = sides[i];
            if (s != null && s.gameObject.activeSelf) { side = s; break; }
        }

        if (pack.IsOpen || side != null)
        {
            float margin = Mathf.Max(0f, q.windowScreenMargin);
            float above = Mathf.Max(q.windowAboveHeight, g.headerHeight);
            float width = p.sizeDelta.x + (side != null ? q.windowGap + side.sizeDelta.x : 0f);
            float body = Mathf.Max(p.sizeDelta.y, side != null ? side.sizeDelta.y : 0f);
            bool originalFits = left + width + margin <= sw && top + body + margin <= sh;
            if (!originalFits)
            {
                width = Mathf.Max(1f, width);
                scale = Mathf.Min(1f, Mathf.Min(Mathf.Max(1f, sw - 2f * margin) / width,
                    Mathf.Max(1f, sh - 2f * margin) / Mathf.Max(1f, above + body)));
                left = Mathf.Clamp(left, margin, Mathf.Max(margin, sw - margin - width * scale));
                top = Mathf.Clamp(top, margin + above * scale,
                    Mathf.Max(margin + above * scale, sh - margin - body * scale));
            }
        }

        Set(p, new Vector2(left, -top), scale);
        for (int i = 0; i < sides.Count; i++)
        {
            RectTransform s = sides[i];
            if (s == null) continue;
            s.anchorMin = s.anchorMax = new Vector2(0f, 1f);
            s.pivot = new Vector2(0f, 1f);
            Set(s, new Vector2(left + (p.sizeDelta.x + q.windowGap) * scale, -top), scale);
        }
    }

    static void Set(RectTransform rt, Vector2 pos, float scale)
    {
        if (rt.anchoredPosition != pos) rt.anchoredPosition = pos;
        Vector3 v = new Vector3(scale, scale, 1f);
        if (rt.localScale.x != scale || rt.localScale.y != scale) rt.localScale = v;
    }
}
