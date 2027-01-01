using System.Collections.Generic;
using UnityEngine;

public partial class YardRoutineTown
{
    public class PlaceholderLabel
    {
        public TextMesh text;
        public MeshRenderer renderer;
        public Transform owner;
        public Vector3 basePosition;
        public float distance;
        public Rect area;
    }

    readonly List<PlaceholderLabel> markerLabels = new List<PlaceholderLabel>();
    readonly List<PlaceholderLabel> nearbyLabels = new List<PlaceholderLabel>();
    TopDownWalker labelPlayer;

    void LateUpdate()
    {
        if (!initialized) return;
        if (labelPlayer == null) labelPlayer = Object.FindObjectOfType<TopDownWalker>();
        YardTuning.QaFixesGroup q = YardTuning.Current.qaFixes;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        nearbyLabels.Clear();

        foreach (YardRoutine npc in YardRoutine.ActiveNpcs)
            if (npc != null) npc.CollectLabel(nearbyLabels);
        foreach (PlaceholderLabel marker in markerLabels)
        {
            if (marker.text == null || marker.renderer == null) continue;
            marker.renderer.enabled = false;
            nearbyLabels.Add(marker);
        }
        if (labelPlayer == null) return;

        var shown = new List<PlaceholderLabel>();
        foreach (PlaceholderLabel l in nearbyLabels)
        {
            l.distance = Vector2.Distance(labelPlayer.Feet(), l.owner.position) / tile;
            l.text.transform.localPosition = l.basePosition;
            if (l.distance <= q.npcLabelDistanceTiles) shown.Add(l);
        }
        shown.Sort((a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < shown.Count; i++)
        {
            PlaceholderLabel l = shown[i];
            string[] lines = (l.text.text ?? "").Split('\n');
            int longest = 0;
            foreach (string line in lines) longest = Mathf.Max(longest, line.Length);
            float w = Mathf.Max(1, longest) * q.npcLabelWidthPerCharacterTiles;
            float h = lines.Length * q.npcLabelLineHeightTiles;
            Vector2 offset = l.text.transform.position;
            offset = offset / tile;

            bool below = l.text.anchor == TextAnchor.UpperCenter;
            for (int attempt = 0; attempt < q.npcLabelOffsetAttempts; attempt++)
            {
                float shift = attempt * (h + q.npcLabelGapTiles) * (below ? -1f : 1f);
                float bottom = below ? offset.y + shift - h : offset.y + shift;
                l.area = new Rect(offset.x - w / 2f, bottom, w, h);
                bool overlap = false;
                for (int j = 0; j < i; j++)
                {
                    if (!shown[j].renderer.enabled) continue;
                    Rect o = shown[j].area;
                    if (l.area.x < o.x + o.width && l.area.x + l.area.width > o.x &&
                        l.area.y < o.y + o.height && l.area.y + l.area.height > o.y)
                    {
                        overlap = true;
                        break;
                    }
                }
                if (!overlap)
                {
                    l.text.transform.position += new Vector3(0f, shift * tile, 0f);
                    l.renderer.enabled = true;
                    break;
                }
            }
        }
    }
}
