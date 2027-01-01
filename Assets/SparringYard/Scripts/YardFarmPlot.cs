using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tilled soil plot that grows crops (turnips and wheat) over watered game days.
// Saved per chunk by YardChunks.
public class YardFarmPlot : MonoBehaviour
{
    public static readonly List<YardFarmPlot> ActivePlots = new List<YardFarmPlot>();

    // Watering charges remaining from the last water skin drink used on a farm plot.
    public static int WaterChargesLeft { get; set; }

    static Sprite drySoilSprite;
    static Sprite wetSoilSprite;
    static Sprite[] turnipSprites;
    static Sprite[] wheatSprites;
    static bool menuRegistered;

    string cropId = "";
    float growthMinutes;
    float waterLeftMinutes;
    float seenMinutes = -1f;

    SpriteRenderer soilRend;
    SpriteRenderer cropRend;
    TextMesh label;
    MeshRenderer labelRend;

    public string CropId { get { return cropId; } }
    public bool HasCrop { get { return !string.IsNullOrEmpty(cropId); } }
    public bool IsWatered { get { return waterLeftMinutes > 0.01f; } }

    public bool IsMature
    {
        get
        {
            if (!HasCrop) return false;
            return growthMinutes >= RequiredGrowMinutes(cropId) - 0.01f;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!menuRegistered)
        {
            menuRegistered = true;
            YardDefense.RegisterObjectMenu(() => UnderCursor() != null);
        }
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (YardSave.InMenu())
        {
            ActivePlots.Clear();
            WaterChargesLeft = 0;
        }
    }

    void OnEnable()
    {
        if (!ActivePlots.Contains(this)) ActivePlots.Add(this);
    }

    void OnDisable()
    {
        ActivePlots.Remove(this);
    }

    void Awake()
    {
        EnsureSprites();
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());

        soilRend = gameObject.AddComponent<SpriteRenderer>();
        soilRend.sprite = drySoilSprite;
        soilRend.sortingOrder = -10;
        transform.localScale = new Vector3(tile, tile, 1f);

        var cropGo = new GameObject("Crop");
        cropGo.transform.SetParent(transform, false);
        cropGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        cropRend = cropGo.AddComponent<SpriteRenderer>();
        cropRend.sortingOrder = YardFit.FootOrder(transform.position.y);

        var labelGo = new GameObject("Label");
        labelGo.transform.SetParent(transform, false);
        labelGo.transform.localPosition = new Vector3(0f, 0.62f, 0f);
        labelGo.transform.localScale = Vector3.one;
        label = labelGo.AddComponent<TextMesh>();
        label.characterSize = YardTuning.Current.farming != null ? YardTuning.Current.farming.labelCharacterSize : 0.06f;
        Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (builtin == null) builtin = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (builtin != null) label.font = builtin;
        label.alignment = TextAlignment.Center;
        label.anchor = TextAnchor.LowerCenter;
        label.fontSize = 36;
        label.color = new Color(0.98f, 0.96f, 0.88f, 1f);
        labelRend = labelGo.GetComponent<MeshRenderer>();
        if (labelRend != null) labelRend.sortingOrder = 16000;
        labelGo.SetActive(false);

        if (YardTime.Current != null) seenMinutes = YardTime.Current.GameMinutes;
        Paint();
    }

    void Update()
    {
        if (YardTime.Current != null)
        {
            float now = YardTime.Current.GameMinutes;
            if (seenMinutes < 0f)
            {
                seenMinutes = now;
            }
            else if (now < seenMinutes)
            {
                // Keep the latest time already counted, so moving the clock back and
                // forward again neither reverses growth nor counts the same time twice.
            }
            else if (now > seenMinutes)
            {
                AdvanceTime(now - seenMinutes);
                seenMinutes = now;
            }
        }

        UpdateHoverLabel();
    }

    void AdvanceTime(float deltaMinutes)
    {
        if (deltaMinutes <= 0f) return;
        bool wasWatered = IsWatered;
        int beforeStage = VisualStage();

        if (waterLeftMinutes > 0f)
        {
            float wateredDelta = Mathf.Min(deltaMinutes, waterLeftMinutes);
            if (HasCrop && !IsMature)
            {
                float req = RequiredGrowMinutes(cropId);
                growthMinutes = Mathf.Min(req, growthMinutes + wateredDelta);
            }
            waterLeftMinutes = Mathf.Max(0f, waterLeftMinutes - deltaMinutes);
        }

        if (wasWatered != IsWatered || beforeStage != VisualStage())
            Paint();
    }

    public void WaterFromRain(float minutes)
    {
        if (minutes <= 0f) return;
        float full = WaterDurationMinutes();
        if (waterLeftMinutes < full)
        {
            waterLeftMinutes = Mathf.Min(full, waterLeftMinutes + minutes);
            Paint();
        }
    }

    void UpdateHoverLabel()
    {
        if (label == null) return;
        bool show = UnderCursor() == this;
        if (label.gameObject.activeSelf != show)
            label.gameObject.SetActive(show);
        if (!show) return;

        if (!HasCrop)
        {
            label.text = IsWatered ? "Tilled soil (Watered)" : "Tilled soil (Dry)";
        }
        else if (IsMature)
        {
            label.text = CropDisplayName(cropId) + " — Ready! (Right-click)";
        }
        else
        {
            float req = Mathf.Max(1f, RequiredGrowMinutes(cropId));
            int pct = Mathf.Clamp(Mathf.FloorToInt((growthMinutes / req) * 100f), 0, 99);
            string state = IsWatered ? "Watered" : "Dry — paused";
            label.text = CropDisplayName(cropId) + " " + pct + "% (" + state + ")";
        }
    }

    int VisualStage()
    {
        if (!HasCrop) return -1;
        float req = Mathf.Max(1f, RequiredGrowMinutes(cropId));
        float frac = Mathf.Clamp01(growthMinutes / req);
        if (frac >= 0.999f) return 3;
        if (frac >= FarmingTuning().shootStageEnd) return 2;
        if (frac >= FarmingTuning().sproutStageEnd) return 1;
        return 0;
    }

    void Paint()
    {
        if (soilRend != null)
            soilRend.sprite = IsWatered ? wetSoilSprite : drySoilSprite;
        if (cropRend != null)
        {
            int st = VisualStage();
            if (st < 0)
            {
                cropRend.sprite = null;
            }
            else
            {
                Sprite[] arr = cropId == "wheat" ? wheatSprites : turnipSprites;
                cropRend.sprite = arr != null && st < arr.Length ? arr[st] : null;
                cropRend.sortingOrder = YardFit.FootOrder(transform.position.y);
            }
        }
    }

    void SyncTime()
    {
        if (YardTime.Current == null) return;
        float now = YardTime.Current.GameMinutes;
        if (seenMinutes < 0f) seenMinutes = now;
        else if (now > seenMinutes)
        {
            AdvanceTime(now - seenMinutes);
            seenMinutes = now;
        }
    }

    public YardSave.FarmPlotData Capture()
    {
        SyncTime();
        return new YardSave.FarmPlotData
        {
            x = transform.position.x,
            y = transform.position.y,
            cropId = cropId ?? "",
            growthMinutes = growthMinutes,
            waterLeftMinutes = waterLeftMinutes,
            lastGameMinutes = seenMinutes >= 0f ? seenMinutes : (YardTime.Current != null ? YardTime.Current.GameMinutes : 0f)
        };
    }

    public static bool Occupies(Vector2 at)
    {
        float minDist = Mathf.Max(0.0001f, YardFit.TileWorld()) * 0.72f;
        for (int i = 0; i < ActivePlots.Count; i++)
            if (ActivePlots[i] != null && Vector2.Distance(ActivePlots[i].transform.position, at) < minDist) return true;
        return false;
    }

    public static YardFarmPlot Restore(YardSave.FarmPlotData data, float currentGameMinutes, Transform parent = null)
    {
        if (data == null) return null;
        var go = new GameObject("FarmPlot");
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(data.x, data.y, 0f);
        YardFarmPlot plot = go.AddComponent<YardFarmPlot>();
        plot.ApplySaved(data, currentGameMinutes);
        return plot;
    }

    void ApplySaved(YardSave.FarmPlotData data, float currentGameMinutes)
    {
        cropId = data.cropId == "turnip" || data.cropId == "wheat" ? data.cropId : "";
        growthMinutes = cropId.Length > 0 ? Mathf.Clamp(data.growthMinutes, 0f, RequiredGrowMinutes(cropId)) : 0f;
        waterLeftMinutes = Mathf.Max(0f, data.waterLeftMinutes);
        seenMinutes = data.lastGameMinutes >= 0f ? data.lastGameMinutes : currentGameMinutes;
        if (currentGameMinutes > seenMinutes)
        {
            AdvanceTime(currentGameMinutes - seenMinutes);
        }
        seenMinutes = currentGameMinutes;
        Paint();
    }

    public static bool TryTill(TopDownWalker walker)
    {
        if (walker == null) return false;
        Vector2 at;
        if (!YardCamp.CursorTile(out at)) return false;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        YardTuning.FarmingGroup tune = FarmingTuning();
        if (Vector2.Distance(walker.Feet(), at) > tile * tune.tillRangeTiles)
        {
            YardHud.ShowMessage("Move closer to till that tile.");
            return false;
        }
        YardChunks chunks = YardChunks.Current;
        if (chunks != null && (chunks.IsDeepWater(at) || (chunks.UsesBiomes &&
            YardWorldGen.IsVisibleWater(chunks.WorldSeed, at, tile, tune.waterTileThreshold))))
        {
            YardHud.ShowMessage("You cannot till water.");
            return false;
        }
        if (!IsTileClearForPlot(at, tile))
        {
            YardHud.ShowMessage("That tile is already occupied.");
            return false;
        }

        var go = new GameObject("FarmPlot");
        go.transform.position = new Vector3(at.x, at.y, 0f);
        go.AddComponent<YardFarmPlot>();
        return true;
    }

    static bool IsTileClearForPlot(Vector2 at, float tile)
    {
        float minDist = tile * 0.72f;
        for (int i = 0; i < ActivePlots.Count; i++)
            if (ActivePlots[i] != null && Vector2.Distance(ActivePlots[i].transform.position, at) < minDist) return false;
        for (int i = 0; i < YardCamp.ActiveCamps.Count; i++)
            if (YardCamp.ActiveCamps[i] != null && Vector2.Distance(YardCamp.ActiveCamps[i].transform.position, at) < minDist) return false;
        for (int i = 0; i < YardSolids.Trees.Count; i++)
            if (YardSolids.Trees[i] != null && Vector2.Distance(YardSolids.Trees[i].transform.position, at) < minDist) return false;
        for (int i = 0; i < YardSolids.Stumps.Count; i++)
            if (YardSolids.Stumps[i] != null && Vector2.Distance(YardSolids.Stumps[i].transform.position, at) < minDist) return false;
        for (int i = 0; i < YardSolids.Bushes.Count; i++)
            if (YardSolids.Bushes[i] != null && !YardSolids.Bushes[i].IsBroken && Vector2.Distance(YardSolids.Bushes[i].transform.position, at) < minDist) return false;
        for (int i = 0; i < YardSolids.Boulders.Count; i++)
            if (YardSolids.Boulders[i] != null && !YardSolids.Boulders[i].IsBroken && Vector2.Distance(YardSolids.Boulders[i].transform.position, at) < minDist) return false;
        YardChest[] chests = Object.FindObjectsOfType<YardChest>();
        for (int i = 0; i < chests.Length; i++)
            if (chests[i] != null && Vector2.Distance(chests[i].transform.position, at) < minDist) return false;
        YardWorkbench[] benches = Object.FindObjectsOfType<YardWorkbench>();
        for (int i = 0; i < benches.Length; i++)
            if (benches[i] != null && Vector2.Distance(benches[i].transform.position, at) < minDist) return false;
        return true;
    }

    public static bool TryPlant(TopDownWalker walker, string seedId)
    {
        if (walker == null) return false;
        string crop = SeedToCrop(seedId);
        if (string.IsNullOrEmpty(crop)) return false;
        YardFarmPlot plot = UnderCursor();
        if (plot == null)
        {
            YardHud.ShowMessage("Till soil with a hoe first before planting.");
            return false;
        }
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        if (Vector2.Distance(walker.Feet(), plot.transform.position) > tile * FarmingTuning().plantRangeTiles)
        {
            YardHud.ShowMessage("Move closer to plant.");
            return false;
        }
        if (plot.HasCrop)
        {
            YardHud.ShowMessage("That plot already has a crop.");
            return false;
        }
        plot.SyncTime();
        plot.cropId = crop;
        plot.growthMinutes = 0f;
        plot.Paint();
        return true;
    }

    public static bool TryWaterWithSkin(TopDownWalker walker, YardPack pack)
    {
        YardFarmPlot plot = UnderCursor();
        if (plot == null) return false;
        return plot.Water(walker, pack);
    }

    public bool Water(TopDownWalker walker, YardPack pack)
    {
        if (this == null) return false;
        SyncTime();
        if (walker == null) walker = Object.FindObjectOfType<TopDownWalker>();
        if (pack == null) pack = Object.FindObjectOfType<YardPack>();
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        if (walker != null && Vector2.Distance(walker.Feet(), transform.position) > tile * FarmingTuning().waterRangeTiles)
        {
            YardHud.ShowMessage("Move closer to water this plot.");
            return false;
        }
        if (IsWatered && waterLeftMinutes >= WaterDurationMinutes() * 0.9f)
        {
            YardHud.ShowMessage("This plot is already watered.");
            return false;
        }
        if (WaterChargesLeft <= 0)
        {
            if (pack == null || !pack.ConsumeWaterSkinDrink())
            {
                YardHud.ShowMessage("Need water in your water skin to water plots.");
                return false;
            }
            WaterChargesLeft = Mathf.Max(1, FarmingTuning().plotsPerWaterDrink);
        }
        WaterChargesLeft--;
        waterLeftMinutes = WaterDurationMinutes();
        Paint();
        return true;
    }

    public bool Harvest(TopDownWalker walker, YardPack pack)
    {
        if (this == null || !IsMature) return false;
        if (walker == null) walker = Object.FindObjectOfType<TopDownWalker>();
        if (pack == null) pack = Object.FindObjectOfType<YardPack>();
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        if (walker != null && Vector2.Distance(walker.Feet(), transform.position) > tile * FarmingTuning().harvestRangeTiles)
        {
            YardHud.ShowMessage("Move closer to harvest.");
            return false;
        }
        if (pack == null) return false;

        YardTuning.FarmingGroup tune = FarmingTuning();
        int minC = Mathf.Max(1, tune.harvestMinCrops);
        int maxC = Mathf.Max(minC, tune.harvestMaxCrops);
        int cropCount = Random.Range(minC, maxC + 1);
        int seedCount = Mathf.Max(0, tune.harvestSeedBonus);
        string seedId = CropToSeed(cropId);

        if (!pack.HasFitForTwo(cropId, cropCount, seedId, seedCount))
        {
            YardHud.ShowMessage("Your pack is full — make room to harvest.");
            return false;
        }

        string harvestedName = CropDisplayName(cropId);
        pack.Give(cropId, cropCount);
        if (seedCount > 0 && !string.IsNullOrEmpty(seedId))
            pack.Give(seedId, seedCount);

        cropId = "";
        growthMinutes = 0f;
        Paint();
        YardHud.ShowMessage("Harvested " + cropCount + " " + harvestedName + (seedCount > 0 ? " and " + seedCount + " seed." : "."));
        return true;
    }

    public static YardFarmPlot UnderCursor()
    {
        Camera cam = Camera.main;
        if (cam == null) return null;
        Vector3 world = cam.ScreenToWorldPoint(Input.mousePosition);
        world.z = 0f;
        YardFarmPlot best = null;
        float bestD = 999f;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        for (int i = 0; i < ActivePlots.Count; i++)
        {
            YardFarmPlot plot = ActivePlots[i];
            if (plot == null) continue;
            float d = Vector2.Distance(world, plot.transform.position);
            if (d > tile * 0.65f || d >= bestD) continue;
            bestD = d;
            best = plot;
        }
        return best;
    }

    void PlantFromMenu(YardPack pack, string seedId)
    {
        if (this == null || pack == null || HasCrop) return;
        TopDownWalker walker = Object.FindObjectOfType<TopDownWalker>();
        if (walker == null || !walker.Alive) return;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        if (Vector2.Distance(walker.Feet(), transform.position) > tile * FarmingTuning().plantRangeTiles)
        {
            YardHud.ShowMessage("Move closer to plant.");
            return;
        }
        if (!pack.Consume(seedId, 1)) return;
        SyncTime();
        cropId = SeedToCrop(seedId);
        growthMinutes = 0f;
        Paint();
    }

    public void OpenMenu()
    {
        if (YardCamp.Opened() != null || YardCamp.IsMoving || YardSleep.IsSleeping)
        {
            YardAct.Hide();
            return;
        }
        foreach (YardChest chest in Object.FindObjectsOfType<YardChest>())
        {
            if (chest != null && chest.IsOpen) { YardAct.Hide(); return; }
        }
        var choices = new List<YardAct.Choice>();
        TopDownWalker walker = Object.FindObjectOfType<TopDownWalker>();
        YardPack pack = Object.FindObjectOfType<YardPack>();

        if (IsMature)
        {
            choices.Add(new YardAct.Choice { label = "Harvest " + CropDisplayName(cropId), act = () => Harvest(walker, pack) });
        }
        if (!IsWatered && !IsMature)
        {
            choices.Add(new YardAct.Choice { label = "Water plot", act = () => Water(walker, pack) });
        }
        if (!HasCrop && pack != null)
        {
            if (pack.Count("turnipSeed") > 0)
            {
                choices.Add(new YardAct.Choice
                {
                    label = "Plant Turnip seeds",
                    act = () => PlantFromMenu(pack, "turnipSeed")
                });
            }
            if (pack.Count("wheatSeed") > 0)
            {
                choices.Add(new YardAct.Choice
                {
                    label = "Plant Wheat seeds",
                    act = () => PlantFromMenu(pack, "wheatSeed")
                });
            }
            choices.Add(new YardAct.Choice { label = "Clear plot", act = () =>
                {
                    if (this == null || HasCrop) return;
                    TopDownWalker p = Object.FindObjectOfType<TopDownWalker>();
                    float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
                    if (p == null || !p.Alive) return;
                    if (Vector2.Distance(p.Feet(), transform.position) > tile * FarmingTuning().tillRangeTiles)
                    {
                        YardHud.ShowMessage("Move closer to clear this plot.");
                        return;
                    }
                    ActivePlots.Remove(this);
                    Destroy(gameObject);
                } });
        }

        if (choices.Count > 0)
            YardAct.Show(Input.mousePosition, choices);
    }

    static YardTuning.FarmingGroup FarmingTuning()
    {
        return YardTuning.Current.farming != null ? YardTuning.Current.farming : new YardTuning.FarmingGroup();
    }

    static float WaterDurationMinutes()
    {
        return Mathf.Max(60f, FarmingTuning().wateringDurationDays * 1440f);
    }

    static float RequiredGrowMinutes(string crop)
    {
        YardTuning.FarmingGroup t = FarmingTuning();
        float days = crop == "wheat" ? t.wheatGrowDays : t.turnipGrowDays;
        return Mathf.Max(60f, days * 1440f);
    }

    static string SeedToCrop(string seedId)
    {
        if (seedId == "turnipSeed") return "turnip";
        if (seedId == "wheatSeed") return "wheat";
        return null;
    }

    static string CropToSeed(string crop)
    {
        if (crop == "turnip") return "turnipSeed";
        if (crop == "wheat") return "wheatSeed";
        return null;
    }

    static string CropDisplayName(string crop)
    {
        if (crop == "wheat") return "Wheat";
        if (crop == "turnip") return "Turnip";
        return "Crop";
    }

    static void EnsureSprites()
    {
        if (drySoilSprite != null) return;
        drySoilSprite = MakeSoilSprite(new Color(0.45f, 0.30f, 0.16f), new Color(0.36f, 0.23f, 0.12f));
        wetSoilSprite = MakeSoilSprite(new Color(0.28f, 0.18f, 0.09f), new Color(0.21f, 0.13f, 0.06f));

        turnipSprites = new Sprite[4];
        wheatSprites = new Sprite[4];
        for (int i = 0; i < 4; i++)
        {
            turnipSprites[i] = MakeCropSprite(false, i);
            wheatSprites[i] = MakeCropSprite(true, i);
        }
    }

    static Sprite MakeSoilSprite(Color baseCol, Color furrowCol)
    {
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                bool border = x == 0 || y == 0 || x == 15 || y == 15;
                bool furrow = (y % 4 == 1) && x > 1 && x < 14;
                Color c = border ? new Color(furrowCol.r * 0.8f, furrowCol.g * 0.8f, furrowCol.b * 0.8f, 0.92f)
                    : (furrow ? furrowCol : baseCol);
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
    }

    static Sprite MakeCropSprite(bool isWheat, int stage)
    {
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Color clear = new Color(0f, 0f, 0f, 0f);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                tex.SetPixel(x, y, clear);

        Color green = new Color(0.28f, 0.65f, 0.24f);
        Color darkGreen = new Color(0.18f, 0.48f, 0.16f);
        Color gold = new Color(0.90f, 0.76f, 0.24f);
        Color purple = new Color(0.68f, 0.30f, 0.62f);
        Color cream = new Color(0.92f, 0.88f, 0.78f);

        if (stage == 0)
        {
            // Small seeds / sprouts
            tex.SetPixel(5, 4, green); tex.SetPixel(5, 5, green);
            tex.SetPixel(10, 5, green); tex.SetPixel(10, 6, green);
            tex.SetPixel(8, 3, darkGreen);
        }
        else if (stage == 1)
        {
            // Short shoots
            for (int y = 3; y <= 7; y++) { tex.SetPixel(5, y, green); tex.SetPixel(10, y, green); }
            tex.SetPixel(4, 7, darkGreen); tex.SetPixel(11, 7, darkGreen);
        }
        else if (stage == 2)
        {
            // Taller leafy stalks
            for (int y = 3; y <= 10; y++)
            {
                tex.SetPixel(5, y, green);
                tex.SetPixel(8, y, darkGreen);
                tex.SetPixel(11, y, green);
            }
            if (isWheat)
            {
                tex.SetPixel(5, 11, gold); tex.SetPixel(8, 11, gold); tex.SetPixel(11, 11, gold);
            }
        }
        else
        {
            // Mature stage 3
            if (isWheat)
            {
                for (int x = 3; x <= 12; x += 3)
                {
                    for (int y = 2; y <= 8; y++) tex.SetPixel(x, y, darkGreen);
                    for (int y = 8; y <= 14; y++)
                    {
                        tex.SetPixel(x, y, gold);
                        if (x + 1 < 15) tex.SetPixel(x + 1, y, gold);
                    }
                }
            }
            else
            {
                // Plump turnip bulb + leafy top
                for (int y = 3; y <= 7; y++)
                    for (int x = 5; x <= 10; x++)
                        tex.SetPixel(x, y, y >= 6 ? purple : cream);
                for (int y = 8; y <= 13; y++)
                {
                    tex.SetPixel(7, y, green);
                    tex.SetPixel(8, y, darkGreen);
                    if (y >= 10) { tex.SetPixel(5, y, green); tex.SetPixel(10, y, green); }
                }
            }
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
    }
}
