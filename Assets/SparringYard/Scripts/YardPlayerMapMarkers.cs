using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Player map markers. With the world map open:
// left-click adds a marker, right-click removes the nearest marker,
// typing while a marker is selected labels it, Enter finishes the label.
public class YardPlayerMapMarkers : MonoBehaviour
{
    class Pin
    {
        public Vector2 pos;
        public string label;
        public RectTransform rect;
        public Text text;
    }

    static YardPlayerMapMarkers current;
    readonly List<Pin> pins = new List<Pin>();
    Pin editing;
    bool typing;

    public static YardTuning.PlayerMarkersGroup T
    {
        get
        {
            if (YardTuning.Current.playerMarkers == null) YardTuning.Current.playerMarkers = new YardTuning.PlayerMarkersGroup();
            return YardTuning.Current.playerMarkers;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= Enter;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += Enter;
        Enter(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), UnityEngine.SceneManagement.LoadSceneMode.Single);
    }

    static void Enter(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (YardSave.InMenu()) return;
        if (scene.name != YardSave.YardScene) return;
        if (FindObjectOfType<YardPlayerMapMarkers>() != null) return;
        current = new GameObject("YardPlayerMapMarkers").AddComponent<YardPlayerMapMarkers>();
    }

    void Awake() { current = this; }

    void Update()
    {
        if (!T.enabled) return;
        YardWorldMap map = YardWorldMap.Current;
        if (map == null || !YardWorldMap.IsOpen || map.MarkerParent == null)
        {
            typing = false;
            return;
        }
        if (typing) TypeLabel();
        else if (Input.GetMouseButtonDown(0)) AddAtMouse(map);
        else if (Input.GetMouseButtonDown(1)) RemoveAtMouse(map);
        Draw(map);
    }

    void AddAtMouse(YardWorldMap map)
    {
        Vector2 world;
        if (!map.ScreenToWorld(Input.mousePosition, out world)) return;
        Pin near = Nearest(map, world, T.selectRadiusTiles);
        if (near != null)
        {
            editing = near;
            typing = true;
            return;
        }
        if (pins.Count >= Mathf.Max(1, T.maxMarkers))
        {
            YardHud.ShowMessage("You cannot add more map markers.");
            return;
        }
        var pin = new Pin { pos = world, label = "" };
        pins.Add(pin);
        editing = pin;
        typing = true;
        YardHud.ShowMessage("Marker added. Type a label, then press Enter.");
    }

    void RemoveAtMouse(YardWorldMap map)
    {
        Vector2 world;
        if (!map.ScreenToWorld(Input.mousePosition, out world)) return;
        Pin near = Nearest(map, world, T.selectRadiusTiles);
        if (near == null) return;
        if (near.rect != null) Destroy(near.rect.gameObject);
        pins.Remove(near);
        if (editing == near) { editing = null; typing = false; }
    }

    Pin Nearest(YardWorldMap map, Vector2 world, float tiles)
    {
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        Pin best = null;
        float bestD = Mathf.Max(0.2f, tiles) * tile;
        foreach (Pin p in pins)
        {
            float d = Vector2.Distance(p.pos, world);
            if (d <= bestD) { bestD = d; best = p; }
        }
        return best;
    }

    void TypeLabel()
    {
        if (editing == null) { typing = false; return; }
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Escape))
        {
            typing = false;
            return;
        }
        string typed = Input.inputString;
        if (string.IsNullOrEmpty(typed)) return;
        foreach (char c in typed)
        {
            if (c == '\b')
            {
                if (editing.label.Length > 0) editing.label = editing.label.Substring(0, editing.label.Length - 1);
            }
            else if (c == '\n' || c == '\r') typing = false;
            else if (!char.IsControl(c) && editing.label.Length < Mathf.Max(1, T.maxLabelLength)) editing.label += c;
        }
    }

    void Draw(YardWorldMap map)
    {
        foreach (Pin p in pins)
        {
            if (p.rect == null || p.rect.parent != map.MarkerParent)
            {
                if (p.rect != null) Destroy(p.rect.gameObject);
                var go = new GameObject("PlayerMarker", typeof(RectTransform));
                p.rect = go.transform as RectTransform;
                p.rect.SetParent(map.MarkerParent, false);
                p.rect.anchorMin = Vector2.zero;
                p.rect.anchorMax = Vector2.zero;
                p.rect.pivot = new Vector2(0.5f, 0.5f);
                p.rect.sizeDelta = new Vector2(16f, 16f);
                var img = go.AddComponent<Image>();
                img.color = T.markerColor;
                img.raycastTarget = false;
                var labelGo = new GameObject("Label", typeof(RectTransform));
                var lrt = labelGo.transform as RectTransform;
                lrt.SetParent(p.rect, false);
                lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0f);
                lrt.pivot = new Vector2(0.5f, 1f);
                lrt.sizeDelta = new Vector2(160f, 22f);
                p.text = labelGo.AddComponent<Text>();
                p.text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (p.text.font == null) p.text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                p.text.fontSize = 16;
                p.text.alignment = TextAnchor.UpperCenter;
                p.text.color = Color.white;
                p.text.raycastTarget = false;
                var outline = labelGo.AddComponent<Outline>();
                outline.effectColor = Color.black;
            }
            p.rect.anchoredPosition = map.WorldToMapLocal(p.pos);
            p.rect.gameObject.SetActive(true);
            if (p.text != null) p.text.text = p.label + (typing && editing == p ? "_" : "");
        }
    }

    public static void Capture(YardSave.Slot slot)
    {
        if (slot == null) return;
        slot.playerMapMarkers = new List<YardSave.PlayerMarkerData>();
        if (current == null) return;
        foreach (Pin p in current.pins)
            slot.playerMapMarkers.Add(new YardSave.PlayerMarkerData { x = p.pos.x, y = p.pos.y, label = p.label });
    }

    public static void Restore(YardSave.Slot slot)
    {
        if (current == null) current = FindObjectOfType<YardPlayerMapMarkers>();
        if (current == null || slot == null) return;
        foreach (Pin p in current.pins) if (p.rect != null) Destroy(p.rect.gameObject);
        current.pins.Clear();
        if (slot.playerMapMarkers == null) return;
        foreach (YardSave.PlayerMarkerData d in slot.playerMapMarkers)
            if (d != null) current.pins.Add(new Pin { pos = new Vector2(d.x, d.y), label = d.label ?? "" });
    }
}
