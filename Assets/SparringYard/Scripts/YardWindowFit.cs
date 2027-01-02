using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Keeps the inventory and any open container side by side inside the screen.
public static class YardWindowFit
{
    static readonly List<RectTransform> sides = new List<RectTransform>();

    public static bool SideOpen(out Rect sideRect)
    {
        sideRect = new Rect();
        for (int i = 0; i < sides.Count; i++)
        {
            RectTransform s = sides[i];
            if (s != null && s.gameObject.activeInHierarchy)
            {
                sideRect = new Rect(s.anchoredPosition.x, -s.anchoredPosition.y, s.sizeDelta.x * s.localScale.x, s.sizeDelta.y * s.localScale.y);
                return true;
            }
        }
        return false;
    }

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

        float hotSize = g.EffectiveHotbarSlotSize;
        float hotGap = Mathf.Max(2, g.hotbarGap);
        float hotWidth = pack.HotbarSlotCount * hotSize + (pack.HotbarSlotCount - 1) * hotGap;
        float edge = Mathf.Max(0f, q.windowScreenMargin);
        bool hotbarRight = false;
        // Keep a fixed screen-pixel gap even when both windows are scaled down.
        float sideGap = side != null ? Mathf.Max(16f, q.windowGap) : 0f;

        if (pack.IsOpen || side != null)
        {
            float margin = edge;
            float above = Mathf.Max(q.windowAboveHeight, g.headerHeight);
            float width = Mathf.Max(1f, p.sizeDelta.x + (side != null ? side.sizeDelta.x : 0f));
            float body = Mathf.Max(p.sizeDelta.y, side != null ? side.sizeDelta.y : 0f);
            for (int pass = 0; pass < 2; pass++)
            {
                scale = 1f;
                left = g.windowLeft;
                top = g.windowTop;
                bool originalFits = left + width + sideGap + margin <= sw && top + body + margin <= sh;
                if (pass == 1 && top < margin + above) originalFits = false;
                if (!originalFits)
                {
                    scale = Mathf.Min(1f, Mathf.Min(Mathf.Max(1f, sw - 2f * margin - sideGap) / width,
                        Mathf.Max(1f, sh - 2f * margin) / Mathf.Max(1f, above + body)));
                    left = Mathf.Clamp(left, margin, Mathf.Max(margin, sw - margin - width * scale - sideGap));
                    top = Mathf.Clamp(top, margin + above * scale,
                        Mathf.Max(margin + above * scale, sh - margin - body * scale));
                }
                if (pass == 1 || !pack.IsOpen) break;
                // Cozy UI keeps the hotbar above the inventory, even when the right side has room (720p).
                hotbarRight = !YardCozyArt.UiEnabled && left + width * scale + sideGap + Mathf.Max(0f, q.windowGap) + hotWidth * scale + margin <= sw;
                if (hotbarRight) break;
                // A side container can take the room on the right; leave enough space above instead.
                above = Mathf.Max(above, hotSize + 8f);
            }
        }

        if (YardCozyArt.UiEnabled && pack.IsOpen)
        {
            // Center the inventory, with any open chest or body beside it, as one group.
            float groupW = p.sizeDelta.x * scale + (side != null ? sideGap + side.sizeDelta.x * scale : 0f);
            left = (sw - groupW) * 0.5f;
            float hotAbove = (hotSize + 8f) * scale;
            float bodyH = Mathf.Max(p.sizeDelta.y, side != null ? side.sizeDelta.y : 0f) * scale;
            float groupTop = (sh - (bodyH + hotAbove)) * 0.5f;
            top = groupTop + hotAbove;
            left = Mathf.Clamp(left, edge, Mathf.Max(edge, sw - edge - groupW));
            top = Mathf.Clamp(top, edge + hotAbove, Mathf.Max(edge + hotAbove, sh - edge - bodyH));
        }

        Set(p, new Vector2(left, -top), scale);
        if (pack.IsOpen)
        {
            float hx;
            float hy;
            if (hotbarRight)
            {
                float windowsWidth = p.sizeDelta.x + (side != null ? side.sizeDelta.x : 0f);
                hx = left + windowsWidth * scale + sideGap + Mathf.Max(0f, q.windowGap);
                // Align with the bottom of the inventory, below the status panel.
                hy = top + (p.sizeDelta.y - hotSize) * scale;
            }
            else
            {
                hx = left;
                hy = top - (hotSize + 8f) * scale;
            }
            if (hotbarRight && hx + hotWidth * scale > sw - edge)
            {
                // No room on the right: keep the hotbar above the inventory instead of sliding it over the window.
                hotbarRight = false;
                hx = left;
                hy = top - (hotSize + 8f) * scale;
            }
            hx = Mathf.Clamp(hx, edge, Mathf.Max(edge, sw - edge - hotWidth * scale));
            hy = Mathf.Clamp(hy, edge, Mathf.Max(edge, sh - edge - hotSize * scale));
            pack.PlaceHotbar(true, new Vector2(hx, hy));
        }
        else pack.PlaceHotbar(false, Vector2.zero);
        for (int i = 0; i < sides.Count; i++)
        {
            RectTransform s = sides[i];
            if (s == null) continue;
            s.anchorMin = s.anchorMax = new Vector2(0f, 1f);
            s.pivot = new Vector2(0f, 1f);
            float sideTop = top;
            if (YardCozyArt.UiEnabled)
            {
                // Keep container windows clear of the compact minimal status HUD and clock in the top-right corner.
                float hudW = YardStatusPanel.CurrentHudWidth + 32f;
                float hudH = YardStatusPanel.CurrentHudHeight + 68f;
                float sideRight = left + p.sizeDelta.x * scale + sideGap + s.sizeDelta.x * scale;
                if (sideRight > sw - hudW && sideTop < hudH) sideTop = hudH;
            }
            Set(s, new Vector2(left + p.sizeDelta.x * scale + sideGap, -sideTop), scale);
        }
    }

    // Collects open inventory and container bounds, including their protruding headers.
    public static void CollectOpenWindowRects(YardPack pack, List<Rect> results)
    {
        if (pack == null) return;
        RectTransform p = pack.PanelRoot;
        if (pack.IsOpen && p != null) results.Add(WindowRect(p));
        for (int i = 0; i < sides.Count; i++)
        {
            RectTransform s = sides[i];
            if (s != null && s.gameObject.activeInHierarchy) results.Add(WindowRect(s));
        }
    }

    static Rect WindowRect(RectTransform rt)
    {
        float sx = rt.localScale.x;
        float sy = rt.localScale.y;
        float header = 6f * sy;
        return new Rect(rt.anchoredPosition.x, -rt.anchoredPosition.y - header,
                        rt.sizeDelta.x * sx, rt.sizeDelta.y * sy + header);
    }

    static void Set(RectTransform rt, Vector2 pos, float scale)
    {
        if (rt.anchoredPosition != pos) rt.anchoredPosition = pos;
        Vector3 v = new Vector3(scale, scale, 1f);
        if (rt.localScale.x != scale || rt.localScale.y != scale) rt.localScale = v;
    }
}
