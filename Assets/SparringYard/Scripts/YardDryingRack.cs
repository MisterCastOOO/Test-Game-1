using System.Collections.Generic;
using UnityEngine;

// Camp drying rack. Put meat or berries on it; after a while they become light,
// long-lasting dried food. Placeholder sprite only.
public class YardDryingRack : MonoBehaviour
{
    string item;
    int count;
    float progressHours;

    public static YardTuning.DryingRackGroup T
    {
        get
        {
            if (YardTuning.Current.dryingRack == null) YardTuning.Current.dryingRack = new YardTuning.DryingRackGroup();
            return YardTuning.Current.dryingRack;
        }
    }

    void OnEnable() { YardTime.OnForwardMinutes += Advance; }
    void OnDisable() { YardTime.OnForwardMinutes -= Advance; }

    static string DriedId(string input)
    {
        if (input == "rawmeat" || input == "cookedmeat") return T.driedMeatId;
        if (input == "berries") return "driedberries";
        return null;
    }

    void Advance(float minutes)
    {
        if (count <= 0 || string.IsNullOrEmpty(item) || minutes <= 0f) return;
        progressHours += minutes / 60f;
    }

    bool Done { get { return count > 0 && progressHours >= Mathf.Max(0.01f, T.dryHours); } }

    public void AddChoices(List<YardAct.Choice> choices)
    {
        if (!T.enabled) return;
        if (count <= 0)
        {
            choices.Add(new YardAct.Choice { label = "Hang meat", act = () => Hang("meat") });
            choices.Add(new YardAct.Choice { label = "Hang berries", act = () => Hang("berries") });
        }
        else if (Done)
            choices.Add(new YardAct.Choice { label = "Take dried food (" + count + ")", act = Take });
        else
        {
            int pct = Mathf.Clamp(Mathf.FloorToInt(progressHours / Mathf.Max(0.01f, T.dryHours) * 100f), 0, 99);
            choices.Add(new YardAct.Choice { label = "Drying " + pct + "% - take back", act = TakeBack });
        }
    }

    void Hang(string what)
    {
        YardPack pack = FindObjectOfType<YardPack>();
        if (pack == null || count > 0) return;
        string id = null;
        if (what == "berries") { if (pack.Count("berries") > 0) id = "berries"; }
        else if (pack.Count("rawmeat") > 0) id = "rawmeat";
        else if (pack.Count("cookedmeat") > 0) id = "cookedmeat";
        if (id == null) { YardHud.ShowMessage(what == "berries" ? "You have no berries." : "You have no meat."); return; }
        int n = Mathf.Min(Mathf.Max(1, T.capacity), pack.Count(id));
        if (!pack.Consume(id, n)) return;
        item = id;
        count = n;
        progressHours = 0f;
        YardHud.ShowMessage("Hung " + n + " " + pack.ItemName(id) + " on the drying rack.");
    }

    void Take()
    {
        YardPack pack = FindObjectOfType<YardPack>();
        if (pack == null || !Done) return;
        string dried = DriedId(item);
        int left = 0;
        for (int i = 0; i < count; i++)
            if (!pack.Give(dried, 1)) left++;
        if (left > 0)
        {
            TopDownWalker player = FindObjectOfType<TopDownWalker>();
            YardTwig.SpawnDropped(player != null ? player.Feet() : (Vector2)transform.position, dried, left, -1, -1, null, Color.white);
        }
        YardHud.ShowMessage("Took " + count + " " + pack.ItemName(dried) + ".");
        item = null;
        count = 0;
        progressHours = 0f;
    }

    void TakeBack()
    {
        YardPack pack = FindObjectOfType<YardPack>();
        if (pack == null || count <= 0) return;
        int left = 0;
        for (int i = 0; i < count; i++)
            if (!pack.Give(item, 1)) left++;
        if (left > 0)
        {
            TopDownWalker player = FindObjectOfType<TopDownWalker>();
            YardTwig.SpawnDropped(player != null ? player.Feet() : (Vector2)transform.position, item, left, -1, -1, null, Color.white);
        }
        item = null;
        count = 0;
        progressHours = 0f;
    }

    public void Capture(YardSave.BuildPieceData data)
    {
        data.rackItem = item;
        data.rackCount = count;
        data.rackProgress = progressHours;
    }

    public void Restore(YardSave.BuildPieceData data)
    {
        item = data.rackItem;
        count = Mathf.Max(0, data.rackCount);
        progressHours = Mathf.Max(0f, data.rackProgress);
    }

    static Sprite placeholder;
    public static Sprite PlaceholderSprite()
    {
        if (placeholder != null) return placeholder;
        const int n = 16;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        var px = new Color[n * n];
        Color wood = new Color(0.45f, 0.30f, 0.16f, 1f);
        Color food = new Color(0.62f, 0.22f, 0.20f, 1f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool post = (x == 2 || x == 3 || x == 12 || x == 13) && y >= 1 && y <= 14;
                bool bar = y >= 12 && y <= 13 && x >= 2 && x <= 13;
                bool strip = y >= 6 && y <= 11 && (x == 5 || x == 8 || x == 10);
                px[y * n + x] = post || bar ? wood : strip ? food : Color.clear;
            }
        tex.SetPixels(px);
        tex.Apply();
        placeholder = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), n);
        return placeholder;
    }
}
