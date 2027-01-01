using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// A placed campfire. Fresh until it is lit, then it burns fuel, then it is burnt out.
[DefaultExecutionOrder(-20)]
public class YardCamp : MonoBehaviour
{
    enum Stage { Fresh, Lit, Burnt }

    public static bool ClaimedE { get { return claimFrame == Time.frameCount && claimed; } }
    static bool claimed;
    static int claimFrame = -1;
    static int handledFrame = -1;
    static YardCamp moving;
    static int ateClickFrame = -1;

    public static readonly List<YardCamp> ActiveCamps = new List<YardCamp>();
    public static bool IsMoving { get { return moving != null; } }
    public static bool AteClick { get { return ateClickFrame == Time.frameCount; } }

    Stage stage = Stage.Fresh;
    SpriteRenderer body;
    Sprite fresh;
    Sprite lit;
    Sprite burnt;
    TextMesh prompt;
    MeshRenderer promptRend;
    TopDownWalker player;
    float burnLeft;
    float seen = -1f;
    bool seenBeforeZero;
    bool fed;
    float fuelBarFull;
    string inId;
    int inN;
    string outId;
    int outN;
    string fuelId;
    int fuelN;
    // Cooking: game minutes cooked so far on the item now in Input, and which item that was.
    float cookDone;
    string cookId;
    Text cookRead;

    // Durability of tools temporarily stored in the campfire's slots.
    int inDurability = -1;
    int outDurability = -1;
    int fuelDurability = -1;

    int CampDurability(string which)
    {
        if (which == "out") return outDurability;
        if (which == "fuel") return fuelDurability;
        return inDurability;
    }

    void SetCampDurability(string which, int value)
    {
        if (which == "out") outDurability = value;
        else if (which == "fuel") fuelDurability = value;
        else inDurability = value;
    }
    bool menu;
    GameObject ui;
    Text fuelRead;
    Image fuelFill;
    Font font;

    public bool IsOpen { get { return menu; } }

    public YardSave.CampData Capture()
    {
        // Any time not processed yet is caught up later from fuelSavedAt.
        return new YardSave.CampData
        {
            hasFuelState = true,
            fuelBarFull = fuelBarFull,
            fuelSavedAt = seen,
            fuelSavedBeforeZero = seenBeforeZero,
            x = transform.position.x,
            y = transform.position.y,
            stage = (int)stage,
            burnLeft = burnLeft,
            fed = fed,
            fuelId = fuelN > 0 && !string.IsNullOrEmpty(fuelId) ? fuelId : "",
            fuelN = fuelN > 0 && !string.IsNullOrEmpty(fuelId) ? fuelN : 0,
            inId = inN > 0 && !string.IsNullOrEmpty(inId) ? inId : "",
            inN = inN > 0 && !string.IsNullOrEmpty(inId) ? inN : 0,
            outId = outN > 0 && !string.IsNullOrEmpty(outId) ? outId : "",
            outN = outN > 0 && !string.IsNullOrEmpty(outId) ? outN : 0,
            cookDone = cookDone,
            cookId = !string.IsNullOrEmpty(cookId) ? cookId : "",
        };
    }

    public static YardCamp Restore(YardSave.CampData data, float gameMinutes, Transform parent = null)
    {
        var go = new GameObject("Campfire");
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(data.x, data.y, 0f);
        YardCamp camp = go.AddComponent<YardCamp>();
        camp.ApplySaved(data, gameMinutes);
        return camp;
    }

    void ApplySaved(YardSave.CampData data, float gameMinutes)
    {
        int clamped = Mathf.Clamp(data.stage, 0, 2);
        stage = (Stage)clamped;
        burnLeft = Mathf.Max(0f, data.burnLeft);
        fed = data.fed;
        fuelId = !string.IsNullOrEmpty(data.fuelId) && data.fuelN > 0 ? data.fuelId : null;
        fuelN = fuelId != null ? data.fuelN : 0;
        inId = !string.IsNullOrEmpty(data.inId) && data.inN > 0 ? data.inId : null;
        inN = inId != null ? data.inN : 0;
        outId = !string.IsNullOrEmpty(data.outId) && data.outN > 0 ? data.outId : null;
        outN = outId != null ? data.outN : 0;
        cookDone = Mathf.Max(0f, data.cookDone);
        cookId = !string.IsNullOrEmpty(data.cookId) ? data.cookId : inId;
        seen = gameMinutes;
        seenBeforeZero = false;
        fuelBarFull = Mathf.Max(0f, data.fuelBarFull);
        if (data.hasFuelState)
        {
            // Catch up on time that passed while this campfire's chunk was unloaded.
            if ((data.fuelSavedAt >= 0f || data.fuelSavedBeforeZero) && data.fuelSavedAt < gameMinutes)
            {
                seen = data.fuelSavedAt;
                seenBeforeZero = data.fuelSavedBeforeZero;
            }
        }
        else if (stage == Stage.Fresh || (stage == Stage.Lit && !fed))
        {
            // Old campfires that never received fuel used to burn forever when lit.
            burnLeft += Mathf.Max(0f, YardTuning.Current.fire.startingFuelMinutes);
            fed = burnLeft > 0f;
        }
        if (body != null)
        {
            if (stage == Stage.Lit && lit != null) body.sprite = lit;
            else if (stage == Stage.Burnt && burnt != null) body.sprite = burnt;
            else if (fresh != null) body.sprite = fresh;
        }
        PaintFuel();
        PaintSlots();
    }

    public static YardCamp Opened()
    {
        foreach (YardCamp camp in ActiveCamps)
            if (camp.menu) return camp;
        return null;
    }

    public static bool TryPlace(TopDownWalker walker)
    {
        if (walker == null) return false;
        Vector2 at;
        if (!CursorTile(out at)) return false;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        if (Vector2.Distance(walker.Feet(), at) > tile * YardTuning.Current.fire.placementRangeTiles) return false;
        if (YardChunks.Current != null && YardChunks.Current.IsDeepWater(at)) return false;
        if (YardFarmPlot.Occupies(at)) return false;
        if (YardBuild.Occupies(at)) return false;
        foreach (YardCamp other in ActiveCamps)
        {
            if (Vector2.Distance(other.transform.position, at) < tile * 0.75f) return false;
        }
        var go = new GameObject("Campfire");
        go.transform.position = at;
        go.AddComponent<YardCamp>();
        return true;
    }

    public static bool CursorTile(out Vector2 center)
    {
        center = Vector2.zero;
        Camera cam = Camera.main;
        if (cam == null) return false;
        Vector3 world = cam.ScreenToWorldPoint(Input.mousePosition);
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        center = new Vector2(
            Mathf.Floor(world.x / tile) * tile + tile * 0.5f,
            Mathf.Floor(world.y / tile) * tile + tile * 0.5f);
        return true;
    }

    public static YardCamp UnderCursor()
    {
        Camera cam = Camera.main;
        if (cam == null) return null;
        Vector3 world = cam.ScreenToWorldPoint(Input.mousePosition);
        world.z = 0f;
        YardCamp best = null;
        float bestD = 999f;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        foreach (YardCamp camp in ActiveCamps)
        {
            float d = Vector2.Distance(world, camp.transform.position);
            if (d > tile * 0.85f || d >= bestD) continue;
            bestD = d;
            best = camp;
        }
        return best;
    }

    public void OpenMenu()
    {
        Burn();
        var choices = new System.Collections.Generic.List<YardAct.Choice>();
        YardPack pack = Object.FindObjectOfType<YardPack>();
        choices.Add(new YardAct.Choice { label = FuelLabel(), act = null });
        if (stage != Stage.Lit)
        {
            string lightLabel = stage == Stage.Burnt ? "Relight" : "Light";
            if (!HasFuel()) lightLabel = "Light (need fuel)";
            else if (!HasStarter(pack)) lightLabel = "Light (need starter)";
            choices.Add(new YardAct.Choice { label = lightLabel, act = Light });
        }
        bool anyFuel = false;
        if (pack != null)
        {
            foreach (string fuel in FuelItems)
            {
                string id = fuel;
                float minutes = FuelValue(id);
                if (minutes <= 0.0001f || pack.Count(id) <= 0) continue;
                anyFuel = true;
                choices.Add(new YardAct.Choice
                {
                    label = "Add " + id + " (+" + FuelTime(minutes) + ")",
                    act = () => AddFuel(id)
                });
            }
        }
        if (!anyFuel)
            choices.Add(new YardAct.Choice { label = "Add fuel (none in pack)", act = null });
        choices.Add(new YardAct.Choice { label = "Move", act = BeginMove });
        // Sleep sits next to Move, only beside a lit campfire at night.
        if (YardSleep.CanSleepAt(this))
            choices.Add(new YardAct.Choice { label = "Sleep", act = () => YardSleep.Begin(this) });
        YardAct.Show(Input.mousePosition, choices);
    }

    static readonly string[] FuelItems = { "twig", "thatch", "stick", "log" };

    static float FuelValue(string id)
    {
        YardTuning.FireGroup fire = YardTuning.Current.fire;
        float value = 0f;
        if (id == "twig") value = fire.twigBurnMinutes;
        else if (id == "thatch") value = fire.thatchBurnMinutes;
        else if (id == "stick") value = fire.stickBurnMinutes;
        else if (id == "log") value = fire.logBurnMinutes;
        return Mathf.Max(0f, value);
    }

    float QueuedFuel()
    {
        return fuelN > 0 ? fuelN * FuelValue(fuelId) : 0f;
    }

    float TotalFuel()
    {
        return Mathf.Max(0f, burnLeft) + QueuedFuel();
    }

    bool HasFuel()
    {
        return burnLeft > 0.0001f || (fuelN > 0 && FuelValue(fuelId) > 0.0001f);
    }

    // Adds one item directly. An unlit campfire stays unlit until the player lights it.
    void AddFuel(string id)
    {
        if (this == null) return;
        Burn();
        float minutes = FuelValue(id);
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (minutes <= 0.0001f || pack == null || !pack.Consume(id, 1)) return;
        burnLeft = Mathf.Max(0f, burnLeft) + minutes;
        fed = true;
        fuelBarFull = Mathf.Max(fuelBarFull, TotalFuel());
        PaintFuel();
    }

    void OnEnable()
    {
        if (!ActiveCamps.Contains(this)) ActiveCamps.Add(this);
    }

    void OnDestroy()
    {
        ActiveCamps.Remove(this);
        if (moving == this) moving = null;
    }

    void Awake()
    {
        burnLeft = Mathf.Max(0f, YardTuning.Current.fire.startingFuelMinutes);
        fuelBarFull = burnLeft;
        fed = burnLeft > 0f;
        fresh = Resources.Load<Sprite>("World/CampFresh");
        lit = Resources.Load<Sprite>("World/CampLit");
        burnt = Resources.Load<Sprite>("World/CampBurnt");
        body = gameObject.AddComponent<SpriteRenderer>();
        body.sprite = fresh;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        if (fresh != null)
        {
            float world = fresh.rect.height / Mathf.Max(1f, fresh.pixelsPerUnit);
            float s = (tile * 1.15f) / Mathf.Max(0.0001f, world);
            transform.localScale = new Vector3(s, s, 1f);
        }
        var label = new GameObject("Prompt");
        label.transform.SetParent(transform, false);
        label.transform.localPosition = new Vector3(0f, 0.85f, 0f);
        prompt = label.AddComponent<TextMesh>();
        prompt.text = "E";
        prompt.anchor = TextAnchor.MiddleCenter;
        prompt.alignment = TextAlignment.Center;
        prompt.characterSize = 0.12f;
        prompt.fontSize = 32;
        prompt.color = new Color(0.96f, 0.94f, 0.88f, 1f);
        Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (builtin != null) prompt.font = builtin;
        promptRend = prompt.GetComponent<MeshRenderer>();
        promptRend.sortingOrder = 8000;
        label.SetActive(false);
        font = builtin;
    }

    void LateUpdate()
    {
        if (body != null && body.sprite != null)
            body.sortingOrder = YardFit.FootOrder(body.bounds.min.y);
        if (promptRend == null || player == null) return;
        bool south = player.Feet().y < transform.position.y;
        if (!south)
        {
            promptRend.sortingOrder = 8000;
            return;
        }
        SpriteRenderer playerBody = player.GetComponentInChildren<SpriteRenderer>();
        int playerOrder = playerBody != null ? playerBody.sortingOrder : YardFit.FootOrder(player.Feet().y);
        promptRend.sortingOrder = playerOrder - 2;
    }

    void Update()
    {
        if (player == null) player = Object.FindObjectOfType<TopDownWalker>();
        Burn();
        if (YardDeath.InDeath) return;
        if (moving == this && !YardSkills.BlocksInput && !YardWorldMap.BlocksInput) DriveMove();
        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        if (prompt != null)
        {
            bool canOpen = Near() && this == Nearest();
            bool hovering = !overUi && this == UnderCursor();
            bool show = !menu && moving != this && (canOpen || hovering);
            prompt.gameObject.SetActive(show);
            if (show)
                prompt.text = (canOpen ? "E\n" : "") + FuelLabel();
        }
        if (!YardSkills.BlocksInput && !YardWorldMap.BlocksInput && Input.GetMouseButtonDown(1) && !YardDefense.SuppressesMenus && !overUi && moving != this && this == UnderCursor())
            OpenMenu();
        if (handledFrame == Time.frameCount) return;
        handledFrame = Time.frameCount;
        claimed = false;
        if (YardDeathBag.ClaimedE || YardLootBody.ClaimedE || YardInteract.EConsumed) return;
        if (!Input.GetKeyDown(KeyCode.E)) return;
        if (YardInteract.BlocksWorldE)
        {
            claimed = true;
            claimFrame = Time.frameCount;
            return;
        }
        YardChest chest = YardChest.Relevant();
        if (chest != null && (chest.IsOpen || YardChest.AnyBusy())) return;
        YardCamp open = Opened();
        if (open != null)
        {
            open.Close();
            YardInteract.ConsumeE();
            claimed = true;
            claimFrame = Time.frameCount;
            return;
        }
        if (YardBuild.HasPriorityE()) return;
        YardCamp nearest = NearestAny();
        if (nearest == null || !nearest.Near()) return;
        if (chest != null && ChestCloser(chest, nearest)) return;
        if (player != null && YardInteract.HasCloserTarget(nearest, player.transform.position, Vector2.Distance(nearest.transform.position, player.transform.position))) return;
        nearest.Open();
        YardInteract.ConsumeE();
        claimed = true;
        claimFrame = Time.frameCount;
    }

    // Apply time already elapsed, then follow a backward clock jump without changing fuel.
    public void FinishBeforeRewind()
    {
        Burn();
    }

    public void AfterRewind(float now)
    {
        seen = now;
        seenBeforeZero = false;
    }

    void Burn()
    {
        YardTime time = YardTime.Current;
        if (time == null) return;
        if (seen < 0f && !seenBeforeZero) seen = time.GameMinutes;
        seenBeforeZero = false;
        float delta = time.GameMinutes - seen;
        seen = time.GameMinutes;
        if (delta < 0f) delta = 0f;
        if (stage != Stage.Lit || delta <= 0f)
        {
            PaintFuel();
            return;
        }
        if (!HasFuel())
        {
            Extinguish();
            PaintFuel();
            return;
        }
        while (delta > 0.0001f && stage == Stage.Lit)
        {
            if (burnLeft <= 0.0001f && !PullFuel())
            {
                Extinguish();
                break;
            }
            float use = Mathf.Min(delta, burnLeft);
            burnLeft -= use;
            delta -= use;
            Cook(use);
            if (burnLeft <= 0.0001f && (fuelN <= 0 || FuelValue(fuelId) <= 0.0001f)) Extinguish();
        }
        PaintFuel();
        PaintSlots();
    }

    // What the item in Input turns into, or null if it cannot be cooked.
    static string CookResult(string id)
    {
        if (id == "rawmeat") return "cookedmeat";
        if (id == "berries") return "driedberries";
        if (id == "wheat") return "bread";
        return null;
    }

    static int CookInputNeed(string id)
    {
        if (id == "wheat")
        {
            YardTuning.FarmingGroup f = YardTuning.Current.farming != null ? YardTuning.Current.farming : new YardTuning.FarmingGroup();
            return Mathf.Max(1, f.wheatPerBread);
        }
        return 1;
    }

    static float CookMinutes(string id)
    {
        if (id == "rawmeat") return Mathf.Max(0.01f, YardTuning.Current.cooking.meatCookMinutes);
        if (id == "berries") return Mathf.Max(0.01f, YardTuning.Current.cooking.berriesCookMinutes);
        if (id == "wheat")
        {
            YardTuning.FarmingGroup f = YardTuning.Current.farming != null ? YardTuning.Current.farming : new YardTuning.FarmingGroup();
            return Mathf.Max(0.01f, f.wheatCookMinutes);
        }
        return 0f;
    }

    // Cooks the Input stack while the fire burns. `minutes` is time the
    // fire actually burned, so cooking never runs on time after the fuel ran out.
    void Cook(float minutes)
    {
        int inputNeed = CookInputNeed(inId);
        if (inN < inputNeed || CookResult(inId) == null)
        {
            cookDone = 0f;
            cookId = null;
            return;
        }
        if (cookId != inId)
        {
            cookDone = 0f;
            cookId = inId;
        }
        while (minutes > 0.0001f && inN >= CookInputNeed(inId) && CookResult(inId) != null)
        {
            string result = CookResult(inId);
            float need = CookMinutes(inId);
            float speed = YardSkills.Multiplier(YardSkill.Cooking);
            // Output holds one kind of item. If it holds something else, cooking waits.
            bool blocked = outN > 0 && outId != result;
            float left = (need - cookDone) / speed;
            if (blocked && minutes >= left - 0.0001f)
            {
                cookDone = need;
                return;
            }
            if (minutes < left - 0.0001f)
            {
                cookDone += minutes * speed;
                return;
            }
            minutes -= Mathf.Max(0f, left);
            inN -= CookInputNeed(inId);
            if (inN <= 0) inId = null;
            if (outN <= 0) outId = result;
            outN++;
            cookDone = 0f;
            YardSkills.Gain(YardSkill.Cooking);
        }
    }

    bool PullFuel()
    {
        if (fuelN <= 0) return false;
        float minutes = FuelValue(fuelId);
        if (minutes <= 0.0001f) return false;
        burnLeft += minutes;
        fuelN--;
        if (fuelN <= 0) fuelId = null;
        fed = true;
        return true;
    }

    public void Light()
    {
        if (stage == Stage.Lit) return;
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (!HasStarter(pack) || !HasFuel()) return;
        if (lit == null) lit = Resources.Load<Sprite>("World/CampLit");
        stage = Stage.Lit;
        if (body != null && lit != null) body.sprite = lit;
        if (burnLeft <= 0.0001f) PullFuel();
        fed = true;
        // The last campfire the player lit is where they wake up after dying.
        YardDeath.RememberLit(this);
        YardTime time = YardTime.Current;
        if (time != null) seen = time.GameMinutes;
        PaintFuel();
    }

    static bool HasStarter(YardPack pack)
    {
        if (pack == null) return false;
        if (pack.Count("starter") > 0) return true;
        return pack.Holding && pack.HeldId == "starter";
    }

    void BeginMove()
    {
        moving = this;
        Close();
    }

    void DriveMove()
    {
        if (Input.GetKeyDown(KeyCode.Escape) || (Input.GetMouseButtonDown(1) && YardDefense.CancelsMove))
        {
            if (Input.GetKeyDown(KeyCode.Escape)) YardInteract.ConsumeEsc();
            moving = null;
            return;
        }
        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        if (!Input.GetMouseButtonDown(0) || overUi) return;
        ateClickFrame = Time.frameCount;
        Vector2 at;
        if (!CursorTile(out at)) return;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        if (player != null && Vector2.Distance(player.Feet(), at) > tile * YardTuning.Current.fire.placementRangeTiles) return;
        if (YardChunks.Current != null && YardChunks.Current.IsDeepWater(at)) return;
        if (YardFarmPlot.Occupies(at)) return;
        if (YardBuild.Occupies(at)) return;
        foreach (YardCamp other in ActiveCamps)
        {
            if (other == this) continue;
            if (Vector2.Distance(other.transform.position, at) < tile * 0.75f) return;
        }
        transform.position = new Vector3(at.x, at.y, 0f);
        moving = null;
        YardBuild.MarkSheltersDirty();
        YardDeath.CheckRespawnBed();
    }

    public bool IsLit { get { return stage == Stage.Lit; } }
    public float FuelMinutesLeft { get { return TotalFuel(); } }
    // Applies fuel burned since the last check. Used by smoke tests and the autoplay bot.
    public void ApplyBurn() { Burn(); }
    public bool IsSheltered { get { return false; } } // Hook for future camp shelter card.

    public void ExtinguishKeepFuel()
    {
        Burn();
        if (stage != Stage.Lit) return;
        stage = Stage.Burnt;
        if (body != null && burnt != null) body.sprite = burnt;
    }

    void Extinguish()
    {
        stage = Stage.Burnt;
        burnLeft = 0f;
        fuelBarFull = 0f;
        fed = false;
        if (body != null && burnt != null) body.sprite = burnt;
    }

    void Open()
    {
        Burn();
        menu = true;
        if (ui == null) BuildUi();
        ui.SetActive(true);
        PaintFuel();
        PaintSlots();
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null && !pack.IsOpen) pack.SetOpen(true);
    }

    public void Close()
    {
        menu = false;
        if (ui != null) ui.SetActive(false);
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack != null && pack.IsOpen) pack.SetOpen(false);
    }

    // True when the player stands near at least one burning campfire.
    public static bool LitCampfireNearPlayer()
    {
        YardTuning.SkillBooksGroup books = YardTuning.Current.skillBooks;
        float range = books != null ? books.campfireCookingRangeTiles : 2f;
        return LitCampfireNearPlayer(range);
    }

    public static bool LitCampfireNearPlayer(float rangeTiles)
    {
        TopDownWalker walker = Object.FindObjectOfType<TopDownWalker>();
        if (walker == null) return false;
        float limit = Mathf.Max(0.0001f, YardFit.TileWorld()) * Mathf.Max(0f, rangeTiles);
        foreach (YardCamp camp in ActiveCamps)
        {
            if (camp == null || camp.stage != Stage.Lit) continue;
            if (Vector2.Distance(camp.transform.position, walker.Feet()) <= limit) return true;
        }
        return false;
    }

    bool Near()
    {
        if (player == null) return false;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        return Vector2.Distance(transform.position, player.Feet()) <= tile * 1.35f;
    }

    YardCamp Nearest()
    {
        return NearestAny();
    }

    static YardCamp NearestAny()
    {
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        if (player == null) return null;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        YardCamp best = null;
        float bestD = tile * 1.35f;
        foreach (YardCamp camp in ActiveCamps)
        {
            float d = Vector2.Distance(camp.transform.position, player.Feet());
            if (d <= bestD)
            {
                bestD = d;
                best = camp;
            }
        }
        return best;
    }

    static bool ChestCloser(YardChest chest, YardCamp camp)
    {
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        if (player == null || chest == null || camp == null) return false;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        float chestD = Vector2.Distance(chest.transform.position, player.Feet());
        if (chestD > tile * 1.25f) return false;
        float campD = Vector2.Distance(camp.transform.position, player.Feet());
        return chestD <= campD;
    }

    void BuildUi()
    {
        var canvasGo = new GameObject("FireCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 140;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        ui = canvasGo;

        var panel = NewImage(canvasGo.transform, new Color(0.10f, 0.11f, 0.09f, 0.94f));
        var prt = panel.rectTransform;
        prt.anchorMin = new Vector2(0f, 1f);
        prt.anchorMax = new Vector2(0f, 1f);
        prt.pivot = new Vector2(0f, 1f);
        prt.anchoredPosition = new Vector2(620f, -24f);
        prt.sizeDelta = new Vector2(440f, 284f);
        var rim = panel.gameObject.AddComponent<Outline>();
        rim.effectColor = new Color(0.45f, 0.50f, 0.34f, 1f);
        rim.effectDistance = new Vector2(3f, -3f);

        Heading(panel.transform, "CAMPFIRE", new Vector2(16f, -12f));
        Slot(panel.transform, "in", "Input", new Vector2(98f, -128f));
        Slot(panel.transform, "out", "Output", new Vector2(210f, -128f));
        Slot(panel.transform, "fuel", "Fuel", new Vector2(322f, -128f));
        fuelRead = Heading(panel.transform, "", new Vector2(16f, -196f), 400f, 16);
        fuelRead.color = new Color(0.75f, 0.74f, 0.66f, 1f);
        FuelBar(panel.transform, new Color(0.22f, 0.22f, 0.20f, 1f));
        fuelFill = FuelBar(panel.transform, new Color(0.86f, 0.52f, 0.20f, 1f));
        cookRead = Heading(panel.transform, "", new Vector2(16f, -220f), 400f, 16);
        cookRead.color = new Color(0.75f, 0.74f, 0.66f, 1f);
    }

    void Slot(Transform parent, string which, string title, Vector2 center)
    {
        Text name = Heading(parent, title, new Vector2(center.x - 60f, center.y + 78f), 120f, 20);
        name.alignment = TextAnchor.MiddleCenter;
        name.horizontalOverflow = HorizontalWrapMode.Overflow;
        name.verticalOverflow = VerticalWrapMode.Overflow;
        Image frame = NewImage(parent, new Color(0.227f, 0.227f, 0.227f, 1f));
        var rt = frame.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = center;
        rt.sizeDelta = new Vector2(64f, 64f);
        var slot = frame.gameObject.AddComponent<YardCampSlot>();
        slot.camp = this;
        slot.which = which;
        var icon = NewImage(frame.transform, Color.white);
        icon.raycastTarget = false;
        icon.preserveAspect = true;
        var irt = icon.rectTransform;
        irt.anchorMin = new Vector2(0.12f, 0.12f);
        irt.anchorMax = new Vector2(0.88f, 0.88f);
        irt.offsetMin = Vector2.zero;
        irt.offsetMax = Vector2.zero;
        slot.icon = icon;
        Text count = Heading(frame.transform, "", new Vector2(8f, -40f));
        count.fontSize = 14;
        count.alignment = TextAnchor.LowerRight;
        count.rectTransform.sizeDelta = new Vector2(48f, 20f);
        slot.count = count;
    }

    static void TakeIntoHand(YardPack pack, string id, int count, int durability)
    {
        if (YardDurability.IsTool(id)) pack.SetHeldDurable(id, count, durability);
        else pack.SetHeld(id, count);
    }

    public void ClickSlot(string which)
    {
        // Settle earlier time before changing what the campfire contains.
        Burn();
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null) return;
        string id;
        int count;
        Read(which, out id, out count);
        int storedDurability = CampDurability(which);
        if (!pack.Holding)
        {
            if (count <= 0) return;
            TakeIntoHand(pack, id, count, storedDurability);
            Write(which, null, 0);
        }
        else
        {
            string held = pack.HeldId;
            int heldDurability = pack.HeldDurability;
            if (count <= 0 || (id == held && !YardDurability.IsTool(id)))
            {
                int next = count + pack.HeldCount;
                if (count > 0 && id != held) return;
                Write(which, held, next);
                SetCampDurability(which, YardDurability.IsTool(held) ? heldDurability : -1);
                pack.ClearHeld();
            }
            else
            {
                int heldN = pack.HeldCount;
                TakeIntoHand(pack, id, count, storedDurability);
                Write(which, held, heldN);
                SetCampDurability(which, YardDurability.IsTool(held) ? heldDurability : -1);
            }
        }
        PaintSlots();
        PaintFuel();
    }

    public bool AcceptShift(string id, int count)
    {
        if (count <= 0 || string.IsNullOrEmpty(id)) return false;
        Burn();
        string which = null;
        if (FuelValue(id) > 0.0001f) which = "fuel";
        else
        {
            YardPack pack = Object.FindObjectOfType<YardPack>();
            if (pack != null && pack.Kind(id) == "food") which = "in";
        }
        if (which == null) return false;
        string cur;
        int n;
        Read(which, out cur, out n);
        if (n > 0 && cur != id) return false;
        Write(which, id, n + count);
        PaintSlots();
        PaintFuel();
        return true;
    }

    void Pickup()
    {
        if (stage != Stage.Fresh) return;
        YardPack pack = Object.FindObjectOfType<YardPack>();
        if (pack == null || !pack.Give("camp", 1)) return;
        Spill(pack, inId, inN, inDurability);
        Spill(pack, outId, outN, outDurability);
        Spill(pack, fuelId, fuelN, fuelDurability);
        inId = outId = fuelId = null;
        inN = outN = fuelN = 0;
        Close();
        YardAct.Hide();
        Destroy(gameObject);
    }

    void Spill(YardPack pack, string id, int count, int durability = -1)
    {
        if (count <= 0 || string.IsNullOrEmpty(id)) return;
        if (YardDurability.IsTool(id))
        {
            if (pack.GiveDurable(id, count, durability)) return;
            string pathToIcon = "Items/Axe";
            if (id == "pick") pathToIcon = "Items/Pickaxe";
            else if (id == "crudeAxe") pathToIcon = "Items/CrudeAxe";
            else if (id == "crudePick") pathToIcon = "Items/CrudePickaxe";
            for (int i = 0; i < count; i++)
                YardTwig.Spawn(transform.position, Vector2.up, id, pathToIcon, YardTuning.Current.durability.droppedToolLengthTiles, durability);
            return;
        }
        if (pack.Give(id, count)) return;
        string path = "Items/Stone";
        float size = 0.4f;
        if (id == "twig") path = "Items/Twig";
        else if (id == "log") path = "Items/Log";
        else if (id == "thatch") path = "Items/Thatch";
        else if (id == "flint") path = "Items/Flint";
        else if (id == "starter") path = "Items/Starter";
        else if (id == "bread") path = "Items/Bread";
        else if (id == "rawmeat") path = "Items/RawMeat";
        else if (id == "cookedmeat") path = "Items/CookedMeat";
        else if (id == "hide") { path = "Items/Hide"; size = 0.45f; }
        else if (id == "berries") path = "Items/Berries";
        else if (id == "driedberries") path = "Items/DriedBerries";
        else if (id == "camp") { path = "World/CampFresh"; size = 0.7f; }
        for (int i = 0; i < count; i++)
        {
            Vector2 dir = Random.insideUnitCircle;
            if (dir.sqrMagnitude < 0.01f) dir = Vector2.right;
            YardTwig.Spawn(transform.position, dir.normalized, id, path, size);
        }
    }

    void Read(string which, out string id, out int count)
    {
        if (which == "out") { id = outId; count = outN; return; }
        if (which == "fuel") { id = fuelId; count = fuelN; return; }
        id = inId;
        count = inN;
    }

    void Write(string which, string id, int count)
    {
        if (count <= 0) { id = null; count = 0; }
        if (which == "out") { outId = id; outN = count; return; }
        if (which == "fuel") { fuelId = id; fuelN = count; return; }
        if (id != inId) { cookDone = 0f; cookId = id; }
        inId = id;
        inN = count;
    }

    void PaintSlots()
    {
        if (ui == null) return;
        foreach (YardCampSlot slot in ui.GetComponentsInChildren<YardCampSlot>(true))
        {
            string id;
            int count;
            Read(slot.which, out id, out count);
            YardPack pack = Object.FindObjectOfType<YardPack>();
            Sprite sprite = pack != null ? pack.ItemSprite(id) : null;
            bool filled = count > 0 && sprite != null;
            slot.icon.gameObject.SetActive(filled);
            slot.icon.sprite = sprite;
            slot.icon.color = Color.white;
            slot.count.text = count > 1 ? count.ToString() : "";
        }
    }

    static string FuelTime(float minutes)
    {
        int mins = minutes <= 0.0001f ? 0 : Mathf.CeilToInt(minutes - 0.001f);
        return mins + " min";
    }

    string FuelLabel()
    {
        float total = TotalFuel();
        if (stage == Stage.Lit) return "Fuel: " + FuelTime(total) + " left";
        if (total <= 0.0001f) return "Fuel: empty";
        return "Fuel: " + FuelTime(total) + " (unlit)";
    }

    Image FuelBar(Transform parent, Color color)
    {
        Image bar = NewImage(parent, color);
        bar.raycastTarget = false;
        var rt = bar.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(16f, -252f);
        rt.sizeDelta = new Vector2(408f, 12f);
        return bar;
    }

    void PaintFuel()
    {
        float total = TotalFuel();
        if (total > fuelBarFull) fuelBarFull = total;
        if (fuelRead == null) return;
        string state = stage == Stage.Lit ? "lit" : stage == Stage.Burnt ? "out" : "unlit";
        string stored = fuelN > 0 ? "   (Fuel slot: " + fuelN + " " + fuelId + ")" : "";
        fuelRead.text = "Fuel: " + FuelTime(total) + " left   " + state + stored;
        if (fuelFill != null)
        {
            float fraction = fuelBarFull > 0.0001f ? Mathf.Clamp01(total / fuelBarFull) : 0f;
            fuelFill.rectTransform.sizeDelta = new Vector2(408f * fraction, 12f);
        }
        PaintCook();
    }

    void PaintCook()
    {
        if (cookRead == null) return;
        string result = inN > 0 ? CookResult(inId) : null;
        if (result == null)
        {
            cookRead.text = "";
            return;
        }
        int pct = Mathf.Clamp(Mathf.FloorToInt(cookDone / CookMinutes(inId) * 100f), 0, 100);
        if (stage != Stage.Lit) cookRead.text = "Cooking paused (fire not lit)   " + pct + "%";
        else if (outN > 0 && outId != result && cookDone >= CookMinutes(inId) - 0.0001f) cookRead.text = "Cooking waits (Output holds something else)";
        else cookRead.text = "Cooking   " + pct + "%";
    }

    Image NewImage(Transform parent, Color color)
    {
        var go = new GameObject("Image");
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.color = color;
        return image;
    }

    Text Heading(Transform parent, string value, Vector2 pos, float width = 220f, int size = 22)
    {
        var go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = new Color(0.96f, 0.94f, 0.88f, 1f);
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        var rt = text.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(width, 28f);
        return text;
    }
}

public class YardCampSlot : MonoBehaviour, IPointerClickHandler
{
    public YardCamp camp;
    public string which;
    public Image icon;
    public Text count;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (camp != null) camp.ClickSlot(which);
    }
}

