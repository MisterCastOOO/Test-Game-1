using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Loads Picasso's inventory UI art from Resources/InventoryUI.
// Every caller falls back to the old placeholder boxes when a sprite is missing.
public static class YardInventoryArt
{
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    static readonly Dictionary<string, Sprite> cozyCache = new Dictionary<string, Sprite>();
    static readonly Dictionary<string, Sprite> statusCache = new Dictionary<string, Sprite>();
    static readonly Dictionary<string, Sprite> healthCache = new Dictionary<string, Sprite>();
    static Sprite[] digits;
    static bool digitsChecked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        hdProbe = null;
        hdProbeChecked = false;
        cache.Clear();
        cozyCache.Clear();
        statusCache.Clear();
        healthCache.Clear();
        digits = null;
        digitsChecked = false;
    }

    static Sprite hdProbe;
    static bool hdProbeChecked;

    // Picasso's 32 px slate inventory art. Used only while Cozy UI is on.
    public static bool HdUi
    {
        get
        {
            if (!YardCozyArt.UiEnabled) return false;
            if (!hdProbeChecked)
            {
                hdProbe = Resources.Load<Sprite>("WorldCozy/InventoryUI32/cell_normal");
                hdProbeChecked = true;
            }
            return hdProbe != null;
        }
    }

    // HD cells are an exact 2x of the 32 px art at 1080p (64 px).
    // At 720p, 2x plus a chest beside the inventory does not fit at scale 1,
    // and 48 px would be a 1.5x scale, so 720p uses 32 px (1x).
    public static int EffectiveCozyCellSize()
    {
        if (HdUi)
        {
            int sw = Screen.width;
            int sh = Screen.height;
            if ((sh > 0 && sh < 900) || (sw > 0 && sw < 1500)) return 32;
            return 64;
        }
        int requested = YardTuning.Current != null ? YardTuning.Current.cozyUICellSize : 60;
        int chosen = requested <= 40 ? 40 : 60;
        if (chosen == 60)
        {
            int sw = Screen.width;
            int sh = Screen.height;
            if ((sh > 0 && sh < 840) || (sw > 0 && sw < 1120)) chosen = 40;
        }
        return chosen;
    }

    static string CozyName(string path)
    {
        if (string.IsNullOrEmpty(path)) return path;
        int slash = path.LastIndexOf('/');
        return slash >= 0 ? path.Substring(slash + 1) : path;
    }

    public static Sprite GetCozy(string name)
    {
        if (!YardCozyArt.UiEnabled || string.IsNullOrEmpty(name)) return null;
        Sprite s;
        if (cozyCache.TryGetValue(name, out s)) return s;
        s = Resources.Load<Sprite>("WorldCozy/InventoryUI32/" + name);
        if (s == null) s = Resources.Load<Sprite>("WorldCozy/InventoryUI/" + name);
        cozyCache[name] = s;
        return s;
    }

    public static Sprite GetStatus(string name)
    {
        if (!YardCozyArt.UiEnabled || string.IsNullOrEmpty(name)) return null;
        Sprite s;
        if (statusCache.TryGetValue(name, out s)) return s;
        s = Resources.Load<Sprite>("WorldCozy/StatusUI/" + name);
        statusCache[name] = s;
        return s;
    }

    public static Sprite GetHealth(string name)
    {
        if (!YardCozyArt.UiEnabled || string.IsNullOrEmpty(name)) return null;
        Sprite s;
        if (healthCache.TryGetValue(name, out s)) return s;
        s = Resources.Load<Sprite>("WorldCozy/HealthUI/" + name);
        healthCache[name] = s;
        return s;
    }

    public static Sprite Get(string path)
    {
        if (YardCozyArt.UiEnabled)
        {
            Sprite cozy = GetCozy(CozyName(path));
            if (cozy != null) return cozy;
        }
        Sprite s;
        if (cache.TryGetValue(path, out s)) return s;
        s = Resources.Load<Sprite>("InventoryUI/" + path);
        cache[path] = s;
        return s;
    }

    public static bool Apply(Image image, string path, bool sliced)
    {
        if (image == null) return false;
        Sprite s = Get(path);
        if (s == null) return false;
        image.sprite = s;
        image.color = Color.white;
        image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        return true;
    }

    static Sprite[] Digits()
    {
        if (digitsChecked) return digits;
        digitsChecked = true;
        var loaded = new Sprite[10];
        for (int i = 0; i < 10; i++)
        {
            loaded[i] = Get("extras/digit_" + i);
            if (loaded[i] == null) return null;
        }
        digits = loaded;
        return digits;
    }

    // Draws a number with the 7x9 digit sprites, 6 px advance. Returns false if the art is missing.
    // anchorRight: x is the right edge; otherwise x is the left edge. y is the top edge.
    public static bool DrawDigits(Transform parent, string value, float x, float y, bool anchorRight)
    {
        Sprite[] d = Digits();
        if (d == null || string.IsNullOrEmpty(value)) return false;
        YardTuning.GridInventoryGroup g = YardTuning.Current.gridInventory;
        float advance = g != null ? g.digitAdvance : 6f;
        float dw = g != null ? g.digitWidth : 7f;
        float dh = g != null ? g.digitHeight : 9f;
        float width = (value.Length - 1) * advance + dw;
        float left = anchorRight ? x - width : x;
        var holder = new GameObject("Digits");
        holder.transform.SetParent(parent, false);
        var hrt = holder.AddComponent<RectTransform>();
        hrt.anchorMin = new Vector2(0f, 1f);
        hrt.anchorMax = new Vector2(0f, 1f);
        hrt.pivot = new Vector2(0f, 1f);
        hrt.anchoredPosition = new Vector2(left, -y);
        hrt.sizeDelta = new Vector2(width, dh);
        int n = 0;
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (c < '0' || c > '9') continue;
            var go = new GameObject("D" + c);
            go.transform.SetParent(holder.transform, false);
            var img = go.AddComponent<Image>();
            img.sprite = d[c - '0'];
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(n * advance, 0f);
            rt.sizeDelta = new Vector2(dw, dh);
            n++;
        }
        return true;
    }

    public static string EquipSlotArt(string area)
    {
        switch (area)
        {
            case "head": return "head";
            case "chest": return "chest";
            case "hands": return "hands";
            case "legs": return "legs";
            case "feet": return "feet";
            case "mainHand": return "main_hand";
            case "offHand": return "off_hand";
            case "jewelry": return "ring";
            default: return null;
        }
    }
}

public class YardInventoryClose : MonoBehaviour, UnityEngine.EventSystems.IPointerClickHandler, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
{
    public YardPack pack;

    public void OnPointerClick(UnityEngine.EventSystems.PointerEventData eventData)
    {
        if (eventData.button != UnityEngine.EventSystems.PointerEventData.InputButton.Left) return;
        if (pack != null) pack.SetOpen(false);
    }

    public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData eventData)
    {
        var img = GetComponent<UnityEngine.UI.Image>();
        YardInventoryArt.Apply(img, "window/close_button_hover", false);
    }

    public void OnPointerExit(UnityEngine.EventSystems.PointerEventData eventData)
    {
        var img = GetComponent<UnityEngine.UI.Image>();
        YardInventoryArt.Apply(img, "window/close_button_normal", false);
    }
}
