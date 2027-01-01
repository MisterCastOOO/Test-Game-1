using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public static class PixelLibrary
{
    public static bool Ready;
    static readonly Dictionary<string, Sprite[]> frames = new Dictionary<string, Sprite[]>();
    static readonly Dictionary<string, Sprite> singles = new Dictionary<string, Sprite>();
    static readonly string[] dirs =
    {
        "south", "south-west", "west", "north-west", "north", "north-east", "east", "south-east"
    };

    public static void Load()
    {
        if (Ready) return;
        LoadSet("walk", "PeasantWalk");
        LoadSet("idle", "PeasantIdle");
        LoadSet("run", "PeasantRun");
        LoadSet("attack", "PeasantAttack");
        foreach (string d in dirs)
        {
            Sprite[] idle = LoadDir("DummyIdle/" + d);
            singles["dummy/idle/" + d] = idle.Length > 0 ? idle[0] : null;
            frames["dummy/hit/" + d] = LoadDir("DummyHit/" + d);
        }
        Ready = Clip("walk", "south").Length > 0;
    }

    static void LoadSet(string anim, string folder)
    {
        foreach (string d in dirs)
            frames[anim + "/" + d] = LoadDir(folder + "/" + d);
    }

    static Sprite[] LoadDir(string folder)
    {
        Sprite[] all = Resources.LoadAll<Sprite>(folder);
        if (all == null || all.Length == 0) return new Sprite[0];
        System.Array.Sort(all, (a, b) => string.Compare(a.name, b.name, System.StringComparison.Ordinal));
        return all;
    }

    public static Sprite[] Clip(string anim, string dir)
    {
        Sprite[] set;
        return frames.TryGetValue(anim + "/" + dir, out set) && set != null ? set : new Sprite[0];
    }

    public static Sprite Single(string key)
    {
        Sprite s;
        return singles.TryGetValue(key, out s) ? s : null;
    }

    public static string Facing(Vector2 a)
    {
        string[] order = { "east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east" };
        int i = Mathf.RoundToInt(Mathf.Atan2(a.y, a.x) / (Mathf.PI / 4f));
        i = (i % 8 + 8) % 8;
        return order[i];
    }
}

public static class YardFit
{
    public const float TilePixels = 64f;
    static float cachedTileWorld = -1f;

    public static void SetTileWorld(float value)
    {
        cachedTileWorld = value > 0.0001f ? value : 1f;
    }

    public static void Reset()
    {
        cachedTileWorld = -1f;
    }

    // Same cache as Reset: the chunk world remembers its own tile size.
    public static void ResetTileWorld()
    {
        Reset();
    }

    public static float TileWorld()
    {
        if (cachedTileWorld > 0.0001f) return cachedTileWorld;
        SpriteRenderer ground = null;
        float biggest = 0f;
        foreach (var r in Object.FindObjectsOfType<SpriteRenderer>())
        {
            if (r.sprite == null) continue;
            string n = r.sprite.name.ToLower();
            if (n.Contains("ground") || r.gameObject.name == "Yard")
            {
                ground = r;
                break;
            }
            float area = r.sprite.rect.width * r.sprite.rect.height;
            if (area > biggest)
            {
                biggest = area;
                ground = r;
            }
        }
        if (ground == null || ground.sprite == null) return 1f;
        cachedTileWorld = TilePixels / ground.sprite.pixelsPerUnit * ground.transform.lossyScale.x;
        return cachedTileWorld;
    }

    // opaquePixels is the drawn body, feet to head. Two tiles (6 feet) tall.
    public static void FitPixels(Transform root, Transform graphic, float opaquePixels, float pixelsPerUnit)
    {
        float visible = opaquePixels / Mathf.Max(1f, pixelsPerUnit);
        if (visible < 0.0001f) return;
        float extra = 1f;
        if (graphic != null && graphic != root) extra *= Mathf.Abs(graphic.localScale.x);
        if (root.parent != null) extra *= Mathf.Abs(root.parent.lossyScale.x);
        float s = (TileWorld() * 2f) / visible / Mathf.Max(0.0001f, extra);
        root.localScale = new Vector3(s, s, 1f);
    }

    // Higher order draws in front. South (smaller y) is closer to the camera.
    public static int FootOrder(float footY)
    {
        return 5000 + Mathf.RoundToInt(-footY * 100f);
    }
}

// Live lists of the solid scatter objects, kept up to date as they appear and disappear.
// Walking and pickup checks used to search the whole scene every frame, which gets slow
// once hundreds of trees, bushes, rocks and stones are loaded.
public static class YardSolids
{
    public static readonly System.Collections.Generic.List<YardTree> Trees = new System.Collections.Generic.List<YardTree>();
    public static readonly System.Collections.Generic.List<YardBush> Bushes = new System.Collections.Generic.List<YardBush>();
    public static readonly System.Collections.Generic.List<YardBoulder> Boulders = new System.Collections.Generic.List<YardBoulder>();
    public static readonly System.Collections.Generic.List<YardStump> Stumps = new System.Collections.Generic.List<YardStump>();
    public static readonly System.Collections.Generic.List<YardStone> Stones = new System.Collections.Generic.List<YardStone>();

    public static void Add<T>(System.Collections.Generic.List<T> list, T item) where T : class
    {
        if (item != null && !list.Contains(item)) list.Add(item);
    }

    public static void Remove<T>(System.Collections.Generic.List<T> list, T item) where T : class
    {
        list.Remove(item);
    }
}

public class TopDownWalker : MonoBehaviour
{
    public float speed = 3.6f;
    public int maxHealth = 100;
    public int Health { get; private set; } = 100;
    public int maxThirst = 100;
    public int Thirst { get; private set; } = 50;
    public int maxHunger = 100;
    public int Hunger { get; private set; } = 100;
    public bool Alive { get { return Health > 0; } }
    public float ExactHealth { get { return hp; } }
    public int maxSleep = 100;
    public float Sleep { get; private set; } = 100f;
    // At or below the exhausted threshold, the player moves slower.
    public bool Exhausted { get { return Sleep <= YardTuning.Current.sleep.exhaustedThreshold; } }

    public bool WearingHelmet
    {
        get
        {
            YardPack pack = carryPack != null ? carryPack : GetComponent<YardPack>();
            if (pack == null) pack = Object.FindObjectOfType<YardPack>();
            if (pack != null) carryPack = pack;
            return pack != null && !string.IsNullOrEmpty(pack.EquippedId(YardEquipSlot.Head));
        }
    }

    float hp = 100f;
    float seenMinutes = -1f;

    Transform visual;
    SpriteRenderer body;
    float walkT;
    float attackT;
    float attackSpeed = 1f;
    public float AttackSpeed { get { return attackSpeed; } }
    Vector2 aim = Vector2.down;
    float tile;
    float stopGap;
    float hurt;
    bool pixel;
    float zoom = 5.5f;
    YardPack carryPack;
    PracticeDummy cachedDummy;
    YardChest cachedChest;
    readonly List<YardChunks.LoadedChunk> nearbyChunks = new List<YardChunks.LoadedChunk>(4);

    public bool Attacking { get { return attackT > 0f; } }
    public YardStamina Stamina { get; private set; }
    public YardDefense Defense { get; private set; }

    public YardDefense EnsureDefense()
    {
        if (Defense == null)
        {
            Defense = GetComponent<YardDefense>();
            if (Defense == null) Defense = gameObject.AddComponent<YardDefense>();
        }
        return Defense;
    }

    public void CancelAttack()
    {
        attackT = 0f;
        YardBow.CancelShot();
        SwordSwing swing = GetComponent<SwordSwing>();
        if (swing != null) swing.Cancel();
    }

    // Weapon chosen when the current swing started. Switching hotbar slots mid-swing keeps these stats.
    YardWeaponStats swingStats;
    bool swingSet;
    public YardWeaponStats SwingStats
    {
        get
        {
            if (!swingSet)
            {
                swingStats = YardWeapons.StatsFor(YardWeapons.SelectedId(), false);
                swingSet = true;
            }
            return swingStats;
        }
    }

    // The selected hotbar weapon or tool, or the equipped Main Hand item. Other items leave the hands empty.
    string SwingItemId()
    {
        YardPack pack = carryPack != null ? carryPack : Object.FindObjectOfType<YardPack>();
        if (pack == null) return null;
        string id = pack.ActiveWeaponId();
        if (string.IsNullOrEmpty(id)) return null;
        string kind = pack.Kind(id);
        return kind == "weapon" || kind == "tool" ? id : null;
    }

    public bool BareHandSwing { get; private set; }
    string swingItemId;

    void BeginSwing()
    {
        swingItemId = SwingItemId();
        BareHandSwing = string.IsNullOrEmpty(swingItemId);
        string id = BareHandSwing ? null : YardWeapons.SelectedId();
        bool gathering = false;
        if (YardWeapons.IsAxe(id))
        {
            SwordSwing swing = GetComponent<SwordSwing>();
            gathering = swing != null && swing.AxeTreeAhead();
        }
        swingStats = YardWeapons.StatsFor(id, gathering);
        swingSet = true;
    }

    void Awake()
    {
        visual = transform.Find("Visual");
        body = visual != null ? visual.GetComponent<SpriteRenderer>() : GetComponent<SpriteRenderer>();
    }

    void Start()
    {
        PixelLibrary.Load();
        // Survival numbers come from the tuning table (YardTuning asset in Resources).
        YardTuning.SurvivalGroup survival = YardTuning.Current.survival;
        maxHealth = survival.maxHealth;
        maxThirst = survival.maxThirst;
        maxHunger = survival.maxHunger;
        Health = maxHealth;
        hp = maxHealth;
        Thirst = survival.startThirst;
        Hunger = survival.startHunger;
        // Thirst empties in 20 game hours, about two drinks a day.
        // Hunger empties in 36 game hours, about one meal a day.
        YardTime.Watch("thirst", Thirst, maxThirst, -100f / (survival.thirstEmptyHours * 60f), OnThirst);
        if (YardCharacterData.PendingNewCharacter && YardCharacterData.Active != null)
            ApplyStartingCharacterLocation();
        YardTime.Watch("hunger", Hunger, maxHunger, (-100f / (survival.hungerEmptyHours * 60f)) * YardCharacterData.HungerDrainMultiplier(), OnHunger);
        // Sleep drains while awake. A full bar lasts 20 game hours. Sleeping restores it.
        YardTuning.SleepGroup sleepTune = YardTuning.Current.sleep;
        maxSleep = sleepTune.maxSleep;
        Sleep = Mathf.Clamp(sleepTune.startSleep, 0f, maxSleep);
        YardTime.Watch("sleep", Sleep, maxSleep, -sleepTune.sleepDrainPerHour / 60f, OnSleep);
        Stamina = GetComponent<YardStamina>();
        if (Stamina == null) Stamina = gameObject.AddComponent<YardStamina>();
        Stamina.SetSleep(Sleep);
        Stamina.RefreshMaximum();
        EnsureDefense();
        pixel = PixelLibrary.Ready && body != null;
        if (visual != null)
        {
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
        }
        tile = YardFit.TileWorld();
        speed = tile * YardTuning.Current.movement.walkTilesPerSecond;
        // 0.55 is the old dummy stop, in world units. The sprite fit does not change it.
        stopGap = 0.55f * (2f * tile * 64f / 47f);
        if (pixel)
        {
            Sprite[] idle = PixelLibrary.Clip("idle", "south");
            body.sprite = idle.Length > 0 ? idle[0] : PixelLibrary.Clip("walk", "south")[0];
            // Draw the peasant at native size (64 pixels per unit).
            // His pivot is at his feet, while the player root stays at the body's center
            // to preserve collisions, interaction ranges and the camera.
            if (visual != null) visual.localPosition = new Vector3(0f, -tile, 0f);
        }
        else if (body != null && body.sprite != null)
        {
            YardFit.FitPixels(transform, body.transform, body.sprite.rect.height * 0.84f, body.sprite.pixelsPerUnit);
        }
    }

    bool MenusOpen()
    {
        if (YardSkills.BlocksInput || YardWorldMap.BlocksInput) return true;
        cachedChest = YardChest.Relevant();
        if (cachedChest != null && cachedChest.IsOpen) return true;
        // An open enemy body works like an open chest (card/loot-bodies).
        if (YardLootBody.Opened() != null) return true;
        return YardCamp.Opened() != null;
    }

    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.orthographic = true;
            cam.orthographicSize = tile * zoom;
            cam.transparencySortMode = TransparencySortMode.CustomAxis;
            cam.transparencySortAxis = new Vector3(0f, 0f, 1f);
            cam.backgroundColor = YardEnter.GrassColor;
            Vector3 p = transform.position;
            cam.transform.position = new Vector3(p.x, p.y, -10f);
            YardCozyArt.ApplyCamera(cam, tile);
        }
        SortFeet();
        // Runs after the legacy animation (and any Animator) so the cozy body always wins.
        ShowCozy(cozyMoving, cozyRunning);
        if (cozyBody != null && cozyBody.enabled && body != null)
        {
            // Sort by the cozy feet. The hidden legacy sprite's bounds extend below them,
            // and the practice-dummy pass can also leave the player behind nearby props.
            int cozyOrder = YardFit.FootOrder(cozyBody.bounds.min.y);
            body.sortingOrder = cozyOrder;
            cozyBody.sortingLayerID = body.sortingLayerID;
            cozyBody.sortingOrder = cozyOrder;
            if (cozyHelmet != null && cozyHelmet.enabled)
            {
                cozyHelmet.sortingLayerID = body.sortingLayerID;
                cozyHelmet.sortingOrder = body.sortingOrder + 1;
            }
            if (cozyTool != null && cozyTool.enabled)
            {
                cozyTool.sortingLayerID = body.sortingLayerID;
                cozyTool.sortingOrder = body.sortingOrder + (cozyToolBehind ? -1 : 2);
            }
        }
    }

    // The 2D renderer was sorting by height on screen, so the post always covered the boots.
    // Overlap pulls the knight toward the camera instead.
    void SortFeet()
    {
        if (body == null) return;
        if (cachedDummy == null) cachedDummy = Object.FindObjectOfType<PracticeDummy>();
        PracticeDummy dummy = cachedDummy;
        bool cover = true;
        if (dummy != null)
        {
            bool overlap = false;
            float dummyFoot = dummy.transform.position.y;
            foreach (SpriteRenderer sr in dummy.GetComponentsInChildren<SpriteRenderer>())
            {
                if (sr.sprite == null) continue;
                dummyFoot = Mathf.Min(dummyFoot, YardCozyArt.VisibleBounds(sr).min.y);
                if (body.sprite != null && body.bounds.Intersects(YardCozyArt.VisibleBounds(sr))) overlap = true;
            }
            float knightFoot = body.sprite != null ? body.bounds.min.y : transform.position.y;
            cover = overlap || knightFoot <= dummyFoot + 0.05f;
            int dummyOrder = YardFit.FootOrder(dummyFoot);
            int playerOrder = YardFit.FootOrder(knightFoot);
            if (cover) playerOrder = Mathf.Max(playerOrder, dummyOrder + 4);
            else dummyOrder = Mathf.Max(dummyOrder, playerOrder + 4);
            Vector3 dp = dummy.transform.position;
            dummy.transform.position = new Vector3(dp.x, dp.y, cover ? 0.5f : -0.5f);
            foreach (SpriteRenderer sr in dummy.GetComponentsInChildren<SpriteRenderer>())
                Paint(sr, dummyOrder);
            foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>())
                Paint(sr, playerOrder);
        }
        else
        {
            float knightFoot = body.sprite != null ? body.bounds.min.y : transform.position.y;
            foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>())
                Paint(sr, YardFit.FootOrder(knightFoot));
        }
        Vector3 kp = transform.position;
        transform.position = new Vector3(kp.x, kp.y, cover ? -0.5f : 0.5f);
    }

    static void Paint(SpriteRenderer sr, int order)
    {
        if (sr == null) return;
        sr.sortingLayerID = 0;
        sr.sortingOrder = order;
    }

    void Update()
    {
        if (YardPauseMenu.BlocksInput) return;
        DrainNeeds();
        EnsureDefense().Refresh();

        if (YardDeath.InDeath)
        {
            // Dying or waking up: no moving, attacking, or menus until the screen is clear.
            attackT = 0f;
            if (body != null) body.color = Alive ? Color.white : new Color(0.45f, 0.45f, 0.45f);
            return;
        }

        if (hurt > 0f)
        {
            hurt -= Time.deltaTime;
            if (body != null) body.color = new Color(1f, 0.55f, 0.55f);
        }
        else if (body != null && Alive)
        {
            body.color = Color.white;
        }

        if (!Alive)
        {
            if (body != null) body.color = new Color(0.45f, 0.45f, 0.45f);
            return;
        }

        // Asleep: no moving, attacking, or using items until the player wakes.
        if (YardSleep.IsSleeping) return;

        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        float wheel = Input.mouseScrollDelta.y;
        if (!overUi && !YardWorldMap.BlocksInput && Mathf.Abs(wheel) > 0.01f)
        {
            if (YardCozyArt.Enabled) YardCozyArt.StepZoom(wheel);
            else zoom = Mathf.Clamp(zoom - wheel * 0.45f, 3.2f, 9f);
        }
        bool attackPressed = !YardSkills.BlocksInput && !YardWorldMap.BlocksInput && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.J));
        if (Input.GetMouseButtonDown(0) && !overUi && !MenusOpen() && !YardCamp.AteClick && !YardPack.DropBlocksWorldClick())
        {
            YardPack pack = Object.FindObjectOfType<YardPack>();
            if (pack != null && pack.Holding && (pack.HeldId == "snare" || pack.HeldId == "caltrops"))
            {
                if (YardTraps.TryPlace(this, pack.HeldId)) pack.ConsumeHeldOne();
            }
            else if (pack != null && pack.Holding && (pack.HeldId == "camp" || pack.HeldId == "workbench" || pack.HeldId == "chest"))
            {
                bool placed = pack.HeldId == "camp" ? YardCamp.TryPlace(this)
                    : (pack.HeldId == "workbench" ? YardWorkbench.TryPlace(this) : YardChest.TryPlace(this));
                if (placed) pack.ConsumeHeldOne();
            }
            else if (pack != null && pack.Holding && YardBuild.IsBuildItem(pack.HeldId))
            {
                if (YardBuild.TryPlace(this, pack.HeldId)) pack.ConsumeHeldOne();
            }
            else
            {
                string held = pack != null ? pack.SelectedItemId() : null;
                if (held == "snare" || held == "caltrops")
                {
                    if (YardTraps.TryPlace(this, held)) pack.ConsumeSelectedOne();
                }
                else if (held == "camp" || held == "workbench" || held == "chest")
                {
                    bool placed = held == "camp" ? YardCamp.TryPlace(this)
                        : (held == "workbench" ? YardWorkbench.TryPlace(this) : YardChest.TryPlace(this));
                    if (placed) pack.ConsumeSelectedOne();
                }
                else if (YardBuild.IsBuildItem(held))
                {
                    if (YardBuild.TryPlace(this, held)) pack.ConsumeSelectedOne();
                }
                else if (pack != null && pack.UseSelected()) attackPressed = true;
            }
        }
        Stamina.RefreshMaximum();
        bool staminaExerted = attackT > 0f;
        if (attackPressed && attackT <= 0f && Stamina.CanExert && !Defense.PreventsAttack)
        {
            SwordSwing swing = GetComponent<SwordSwing>();
            bool gathering = swing != null && swing.IsGatheringSwing();
            bool bow = YardBow.HoldingBow();
            // Empty hands only act when facing a bush, which can still be broken by hand.
            bool allowed = !string.IsNullOrEmpty(SwingItemId()) || (swing != null && swing.HasBushAhead());
            if (allowed && (!bow || YardBow.CanShoot()) && Stamina.TrySwing(gathering))
            {
                BeginSwing();
                if (bow) YardBow.BeginShot(swingStats);
                attackT = 0.001f;
                attackSpeed = YardSkills.ToolSpeed() * (YardWounds.Current != null ? YardWounds.Current.AttackSpeedMultiplier() : 1f);
                staminaExerted = true;
            }
        }

        Vector2 move = attackT <= 0f ? ReadMovement() : Vector2.zero;
        if (MenusOpen()) move = Vector2.zero;

        if (move.sqrMagnitude > 1f) move.Normalize();
        bool moving = move.sqrMagnitude > 0.01f;
        bool blocking = Defense.Blocking;
        if (carryPack == null) carryPack = Object.FindObjectOfType<YardPack>();
        int carryLevel = carryPack != null ? carryPack.CarryLoadLevel : 0;
        bool running = moving && !blocking && !YardSneak.IsSneaking && carryLevel < 2 && Stamina.CanExert && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        // An unsplinted fracture stops running.
        if (running && YardWounds.Current != null && !YardWounds.Current.CanRun()) running = false;
        Vector3 beforeMove = transform.position;
        if (moving)
        {
            // Combine all movement slowdowns here; multiply any other slowdown into this value.
            float movementMultiplier = 1f - YardPack.CarrySlowdown(carryLevel);
            // Sneaking slows the player (card/sneaking).
            movementMultiplier *= YardSneak.MoveMultiplier;
            if (Exhausted) movementMultiplier *= 1f - Mathf.Clamp01(YardTuning.Current.sleep.exhaustedSlowFraction);
            // Bruises and unsplinted fractures slow movement.
            if (YardWounds.Current != null) movementMultiplier *= YardWounds.Current.SpeedMultiplier();
            float pace = speed * movementMultiplier;
            if (blocking) pace *= YardTuning.Current.defense.blockMoveFraction;
            else if (running) pace *= YardTuning.Current.movement.runMultiplier;
            transform.position += (Vector3)(move * pace * Time.deltaTime);
            walkT += Time.deltaTime;
            aim = move;
        }

        KeepOffDummy();
        KeepOffSolids();
        StayInside();
        KeepOffWater(beforeMove);
        KeepOffOceanOutside();

        if (Defense.Blocking)
        {
            Defense.Refresh();
            if (Defense.Blocking) aim = Defense.Facing;
        }

        // Only drain stamina if the player actually moved while running.
        Vector2 moved = (Vector2)transform.position - (Vector2)beforeMove;
        if (running && Time.deltaTime > 0f && Vector2.Dot(moved, move) > 0.00001f)
        {
            Stamina.Run(Time.deltaTime);
            staminaExerted = true;
        }

        if (attackT > 0f) attackT += Time.deltaTime * attackSpeed;
        if (attackT >= SwingStats.attackSeconds) attackT = 0f;

        Stamina.Tick(Time.deltaTime, staminaExerted);

        if (body == null) return;
        if (Defense.Blocking && hurt <= 0f) body.color = YardTuning.Current.defense.blockTint;
        if (pixel) ShowPixel(moving, running);
        cozyMoving = moving;
        cozyRunning = running;
    }

    bool cozyMoving;
    bool cozyRunning;

    static Vector2 ReadMovement()
    {
        float x = 0f;
        float y = 0f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) y += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) y -= 1f;
        return new Vector2(x, y);
    }

    SpriteRenderer cozyHelmet;
    SpriteRenderer cozyBody;
    public SpriteRenderer VisibleBodyRenderer
    {
        get { return cozyBody != null && cozyBody.enabled ? cozyBody : body; }
    }
    SpriteRenderer cozyTool;
    bool cozyShown;
    // {0} = tool art (axe, pickaxe, sword), {1} = {south,north,east}_attack_{01..04}.
    const string CozyToolPattern = "Character/tool_{0}_{1}";
    readonly System.Collections.Generic.Dictionary<string, bool> missingCozyTools = new System.Collections.Generic.Dictionary<string, bool>();
    bool cozyToolBehind;

    static string CozyToolArt(string id)
    {
        switch (id)
        {
            case "axe":
            case "crudeAxe": return "axe";
            case "pick":
            case "crudePick": return "pickaxe";
            case "sword": return "sword";
            default: return null;
        }
    }

    void ShowCozyTool(string suffix, bool flip)
    {
        Sprite sprite = null;
        string art = attackT > 0f && !BareHandSwing && suffix.Contains("_attack_")
            ? CozyToolArt(SwingItemId()) : null;
        if (art != null)
        {
            string path = string.Format(CozyToolPattern, art, suffix);
            if (!missingCozyTools.ContainsKey(path))
            {
                sprite = YardCozyArt.Load(path);
                if (sprite == null) missingCozyTools[path] = true;
            }
        }
        if (sprite == null)
        {
            if (cozyTool != null) cozyTool.enabled = false;
            return;
        }
        if (cozyTool == null)
        {
            var go = new GameObject("CozyTool");
            go.transform.SetParent(body.transform, false);
            cozyTool = go.AddComponent<SpriteRenderer>();
        }
        cozyTool.enabled = true;
        cozyTool.sprite = sprite;
        cozyTool.flipX = flip;
        cozyTool.transform.localPosition = cozyBody.transform.localPosition;
        cozyTool.transform.localRotation = cozyBody.transform.localRotation;
        cozyTool.transform.localScale = cozyBody.transform.localScale;
        cozyTool.color = body.color;
        cozyTool.sortingLayerID = cozyBody.sortingLayerID;
        // Facing north, the tool is drawn behind the body.
        cozyToolBehind = suffix.StartsWith("north_");
        cozyTool.sortingOrder = cozyBody.sortingOrder + (cozyToolBehind ? -1 : 2);
    }

    bool ShowCozy(bool moving, bool running)
    {
        if (!YardCozyArt.Enabled || body == null)
        {
            if (cozyShown)
            {
                cozyShown = false;
                if (cozyHelmet != null) cozyHelmet.enabled = false;
                if (cozyTool != null) cozyTool.enabled = false;
                if (cozyBody != null) cozyBody.enabled = false;
                if (body != null) body.enabled = true;
                if (visual != null) visual.localScale = Vector3.one;
            }
            return false;
        }
        string facing = PixelLibrary.Facing(aim);
        string dir = facing == "north" || facing == "south" ? facing : (facing.Contains("west") ? "west" : "east");
        bool walk = moving;
        string anim = attackT > 0f ? (BareHandSwing ? "idle" : "attack") : !moving ? "idle" : running ? "run" : "walk";
        int count = anim == "idle" ? 2 : 4;
        YardTuning.MovementGroup movement = YardTuning.Current.movement;
        float fps = anim == "run" ? Mathf.Max(0f, movement.runAnimationFps) : anim == "idle" ? Mathf.Max(0f, movement.idleAnimationFps) : Mathf.Max(0f, movement.walkAnimationFps);
        int tick = Mathf.FloorToInt((walk ? walkT : Time.time) * fps);
        int frame = ((tick % count) + count) % count;
        if (anim == "attack")
            frame = Mathf.Clamp(Mathf.FloorToInt(attackT / Mathf.Max(0.0001f, SwingStats.attackSeconds) * count), 0, count - 1);
        // West uses the east art flipped; there are no west sprite files.
        string suffix = (dir == "west" ? "east" : dir) + "_" + anim + "_0" + (frame + 1);
        Sprite sprite = YardCozyArt.Load("Character/peasant_" + suffix);
        // A missing frame keeps the last cozy frame instead of flashing the old sprite.
        if (sprite == null && cozyBody != null) sprite = cozyBody.sprite;
        if (sprite == null)
        {
            if (cozyShown)
            {
                cozyShown = false;
                if (cozyHelmet != null) cozyHelmet.enabled = false;
                if (cozyTool != null) cozyTool.enabled = false;
                if (cozyBody != null) cozyBody.enabled = false;
                body.enabled = true;
            }
            return false;
        }
        if (cozyBody == null)
        {
            var bodyGo = new GameObject("CozyBody");
            bodyGo.transform.SetParent(body.transform, false);
            cozyBody = bodyGo.AddComponent<SpriteRenderer>();
        }
        // Keep the original sprite on the player renderer so its bounds stay the same.
        body.enabled = false;
        cozyBody.enabled = true;
        cozyBody.sprite = sprite;
        bool flip = dir == "west";
        cozyBody.flipX = flip;
        cozyBody.sortingLayerID = body.sortingLayerID;
        cozyBody.sortingOrder = body.sortingOrder;
        cozyBody.color = body.color;
        if (visual != null) visual.localScale = Vector3.one;
        Sprite helmet = YardCozyArt.Load("Character/helmet_" + suffix);
        if (helmet != null)
        {
            if (cozyHelmet == null)
            {
                var go = new GameObject("CozyHelmet");
                // Sibling of the body, not a child, so the body's west flip never moves or hides it.
                go.transform.SetParent(body.transform, false);
                cozyHelmet = go.AddComponent<SpriteRenderer>();
            }
            if (carryPack == null) carryPack = Object.FindObjectOfType<YardPack>();
            bool wearingHelmet = carryPack != null && !string.IsNullOrEmpty(carryPack.EquippedId(YardEquipSlot.Head));
            cozyHelmet.enabled = wearingHelmet;
            cozyHelmet.sprite = helmet;
            cozyHelmet.flipX = flip;
            cozyHelmet.transform.localPosition = cozyBody.transform.localPosition;
            cozyHelmet.transform.localScale = cozyBody.transform.localScale;
            cozyHelmet.color = body.color;
            cozyHelmet.sortingLayerID = cozyBody.sortingLayerID;
            cozyHelmet.sortingOrder = cozyBody.sortingOrder + 1;
        }
        else if (cozyHelmet != null) cozyHelmet.enabled = false;
        ShowCozyTool(suffix, flip);
        cozyShown = true;
        return true;
    }

    void ShowPixel(bool moving, bool running)
    {
        string dir = PixelLibrary.Facing(aim);
        string anim = attackT > 0f ? (BareHandSwing ? "idle" : "attack") : !moving ? "idle" : running ? "run" : "walk";
        Sprite[] set = PixelLibrary.Clip(anim, dir);
        if (set.Length == 0 && anim != "walk") set = PixelLibrary.Clip("walk", dir);
        if (set.Length == 0) return;
        if (anim == "attack")
        {
            // All attack frames are spread evenly across this weapon's attack length.
            int frame = Mathf.Clamp(Mathf.FloorToInt(attackT / SwingStats.attackSeconds * set.Length), 0, set.Length - 1);
            body.sprite = set[frame];
            return;
        }
        YardTuning.MovementGroup movement = YardTuning.Current.movement;
        float fps = anim == "run" ? Mathf.Max(0f, movement.runAnimationFps) : anim == "idle" ? Mathf.Max(0f, movement.idleAnimationFps) : Mathf.Max(0f, movement.walkAnimationFps);
        int tick = Mathf.FloorToInt((anim == "idle" ? Time.time : walkT) * fps);
        body.sprite = set[LoopFrame(tick, set.Length, anim, dir)];
    }

    void KeepOffDummy()
    {
        if (stopGap <= 0.0001f) return;
        if (cachedDummy == null) cachedDummy = Object.FindObjectOfType<PracticeDummy>();
        if (cachedDummy != null) PushOut(cachedDummy.transform.position, stopGap);
    }

    void KeepOffSolids()
    {
        float span = Mathf.Max(0.0001f, tile);
        Vector2 feet = Feet();
        Vector2 at = feet;
        if (YardChunks.Current != null)
        {
            YardChunks.Current.FillNearbyChunks(feet, span * 3f, nearbyChunks);
            for (int c = 0; c < nearbyChunks.Count; c++)
            {
                YardChunks.LoadedChunk chunk = nearbyChunks[c];
                for (int i = 0; i < chunk.trees.Count; i++)
                {
                    YardTree tree = chunk.trees[i];
                    if (tree == null) continue;
                    SpriteRenderer sr = tree.GetComponent<SpriteRenderer>();
                    if (sr == null || sr.sprite == null) continue;
                    if (tree.Down)
                    {
                        at = PushRect(at, tree.FallenBody(), span * 0.04f);
                        continue;
                    }
                    Vector2 trunk = new Vector2(YardCozyArt.VisibleBounds(sr).center.x, YardCozyArt.VisibleBounds(sr).min.y);
                    at = PushCircle(at, trunk, span * 0.72f);
                }
                for (int i = 0; i < chunk.bushes.Count; i++)
                {
                    YardBush bush = chunk.bushes[i];
                    if (bush == null) continue;
                    SpriteRenderer sr = bush.GetComponent<SpriteRenderer>();
                    if (sr == null || sr.sprite == null) continue;
                    Vector2 stump = new Vector2(YardCozyArt.VisibleBounds(sr).center.x, YardCozyArt.VisibleBounds(sr).min.y);
                    at = PushCircle(at, stump, YardCozyArt.Enabled ? Mathf.Max(span * 0.32f, YardCozyArt.VisibleBounds(sr).extents.x * 0.85f) : span * 0.32f);
                }
                for (int i = 0; i < chunk.boulders.Count; i++)
                {
                    YardBoulder rock = chunk.boulders[i];
                    if (rock == null) continue;
                    SpriteRenderer sr = rock.GetComponent<SpriteRenderer>();
                    if (sr == null || sr.sprite == null) continue;
                    Vector2 foot = new Vector2(YardCozyArt.VisibleBounds(sr).center.x, YardCozyArt.VisibleBounds(sr).min.y);
                    at = PushCircle(at, foot, YardCozyArt.Enabled ? Mathf.Max(span * 0.42f, YardCozyArt.VisibleBounds(sr).extents.x * 0.85f) : span * 0.42f);
                }
                for (int i = 0; i < chunk.stumps.Count; i++)
                {
                    YardStump stump = chunk.stumps[i];
                    if (stump == null) continue;
                    SpriteRenderer sr = stump.GetComponent<SpriteRenderer>();
                    if (sr == null || sr.sprite == null) continue;
                    Vector2 mid = new Vector2(YardCozyArt.VisibleBounds(sr).center.x, YardCozyArt.VisibleBounds(sr).min.y + YardCozyArt.VisibleBounds(sr).size.y * 0.35f);
                    at = PushCircle(at, mid, YardCozyArt.VisibleBounds(sr).extents.x * 0.82f);
                }
            }
        }
        else
        {
            foreach (YardTree tree in YardSolids.Trees)
            {
                if (tree == null) continue;
                SpriteRenderer sr = tree.GetComponent<SpriteRenderer>();
                if (sr == null || sr.sprite == null) continue;
                if (tree.Down)
                {
                    at = PushRect(at, tree.FallenBody(), span * 0.04f);
                    continue;
                }
                Vector2 trunk = new Vector2(YardCozyArt.VisibleBounds(sr).center.x, YardCozyArt.VisibleBounds(sr).min.y);
                at = PushCircle(at, trunk, span * 0.72f);
            }
            foreach (YardBush bush in YardSolids.Bushes)
            {
                if (bush == null) continue;
                SpriteRenderer sr = bush.GetComponent<SpriteRenderer>();
                if (sr == null || sr.sprite == null) continue;
                Vector2 stump = new Vector2(YardCozyArt.VisibleBounds(sr).center.x, YardCozyArt.VisibleBounds(sr).min.y);
                at = PushCircle(at, stump, YardCozyArt.Enabled ? Mathf.Max(span * 0.32f, YardCozyArt.VisibleBounds(sr).extents.x * 0.85f) : span * 0.32f);
            }
            foreach (YardBoulder rock in YardSolids.Boulders)
            {
                if (rock == null) continue;
                SpriteRenderer sr = rock.GetComponent<SpriteRenderer>();
                if (sr == null || sr.sprite == null) continue;
                Vector2 foot = new Vector2(YardCozyArt.VisibleBounds(sr).center.x, YardCozyArt.VisibleBounds(sr).min.y);
                at = PushCircle(at, foot, YardCozyArt.Enabled ? Mathf.Max(span * 0.42f, YardCozyArt.VisibleBounds(sr).extents.x * 0.85f) : span * 0.42f);
            }
            foreach (YardStump stump in YardSolids.Stumps)
            {
                if (stump == null) continue;
                SpriteRenderer sr = stump.GetComponent<SpriteRenderer>();
                if (sr == null || sr.sprite == null) continue;
                Vector2 mid = new Vector2(YardCozyArt.VisibleBounds(sr).center.x, YardCozyArt.VisibleBounds(sr).min.y + YardCozyArt.VisibleBounds(sr).size.y * 0.35f);
                at = PushCircle(at, mid, YardCozyArt.VisibleBounds(sr).extents.x * 0.82f);
            }
        }
        cachedChest = YardChest.Starter();
        YardChest chest = cachedChest;
        if (chest != null)
        {
            SpriteRenderer box = chest.GetComponent<SpriteRenderer>();
            if (box != null && box.sprite != null)
            {
                Bounds wood = ChestBody(box);
                const float gap = 0.18f;
                var wider = new Bounds();
                wider.SetMinMax(
                    new Vector3(wood.min.x - span * gap, wood.min.y - span * gap, wood.min.z),
                    new Vector3(wood.max.x + span * gap, wood.max.y, wood.max.z));
                at = PushRect(at, wider, span * 0.02f);
            }
        }
        for (int i = 0; i < YardBuild.ActivePieces.Count; i++)
        {
            YardBuild piece = YardBuild.ActivePieces[i];
            if (piece == null || !piece.BlocksMovement) continue;
            at = PushRect(at, piece.SolidBounds(), span * 0.04f);
        }
        if (YardCozyArt.Enabled)
        {
            for (int i = 0; i < YardCamp.ActiveCamps.Count; i++)
            {
                YardCamp camp = YardCamp.ActiveCamps[i];
                if (camp == null) continue;
                SpriteRenderer csr = camp.GetComponent<SpriteRenderer>();
                if (csr == null || csr.sprite == null) continue;
                Bounds cb = YardCozyArt.VisibleBounds(csr);
                Vector2 foot = new Vector2(cb.center.x, cb.min.y + cb.size.y * 0.15f);
                at = PushCircle(at, foot, Mathf.Max(span * 0.35f, cb.extents.x * 0.7f));
            }
        }
        at = YardGeneratedTowns.PushOutOfTownPieces(at, span * 0.04f);
        Vector2 delta = at - feet;
        if (delta.sqrMagnitude > 0f)
            transform.position += (Vector3)delta;
    }

    void KeepOffWater(Vector3 before)
    {
        YardChunks chunks = YardChunks.Current;
        if (chunks == null || !chunks.UsesBiomes) return;
        Vector3 after = transform.position;
        if (after.x == before.x && after.y == before.y) return;
        Vector2 offset = Feet() - (Vector2)after;
        // If an older or externally moved position is already in water, allow leaving it.
        if (chunks.IsDeepWater((Vector2)before + offset)) return;
        if (DryPath(chunks, before, after, offset)) return;
        var slideX = new Vector3(after.x, before.y, after.z);
        var slideY = new Vector3(before.x, after.y, after.z);
        if (Mathf.Abs(slideX.x - before.x) > 0.00001f && DryPath(chunks, before, slideX, offset))
            transform.position = slideX;
        else if (Mathf.Abs(slideY.y - before.y) > 0.00001f && DryPath(chunks, before, slideY, offset))
            transform.position = slideY;
        else
            transform.position = new Vector3(before.x, before.y, after.z);
    }

    bool DryPath(YardChunks chunks, Vector3 from, Vector3 to, Vector2 offset)
    {
        Vector2 a = from;
        Vector2 b = to;
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / Mathf.Max(0.05f, tile * 0.25f)));
        for (int i = 1; i <= steps; i++)
            if (chunks.IsDeepWater(Vector2.Lerp(a, b, (float)i / steps) + offset)) return false;
        return true;
    }

    // If a position is already in deep ocean water, the normal water check allows movement.
    // Never let that carry the player farther out through the world border.
    void KeepOffOceanOutside()
    {
        if (!YardWorldBounds.IsDeepOceanBorder(Feet())) return;
        float t = YardWorldBounds.TileWorld;
        Vector2 feet = Feet();
        float min = (YardWorldBounds.LandMinTile - 1.5f) * t;
        float max = (YardWorldBounds.LandMaxTile + 1.5f) * t;
        var safe = new Vector2(Mathf.Clamp(feet.x, min, max), Mathf.Clamp(feet.y, min, max));
        transform.position += (Vector3)(safe - feet);
    }

    void StayInside()
    {
        if (!YardMap.Ready) return;
        Vector2 feet = Feet();
        float x = Mathf.Clamp(feet.x, YardMap.Min.x, YardMap.Max.x);
        float y = Mathf.Clamp(feet.y, YardMap.Min.y, YardMap.Max.y);
        Vector2 delta = new Vector2(x, y) - feet;
        if (delta.sqrMagnitude > 0f)
            transform.position += (Vector3)delta;
    }

    public Vector2 Feet()
    {
        // The drawn body is two tiles tall and the pivot sits in the middle.
        Vector2 p = transform.position;
        if (tile > 0.0001f) p.y -= tile;
        return p;
    }

    // The frame is 48px with the wood in the lower middle. The back of the lid stays open
    // so the player can stand behind the chest instead of being pushed a body-length north.
    static Bounds ChestBody(SpriteRenderer box)
    {
        Bounds b = box.bounds;
        const float left = 6f / 48f;
        const float right = 44f / 48f;
        const float bottom = 7f / 48f;
        const float top = 7f / 48f + (34f / 48f) * 0.55f;
        var solid = new Bounds();
        solid.SetMinMax(
            new Vector3(b.min.x + b.size.x * left, b.min.y + b.size.y * bottom, b.min.z),
            new Vector3(b.min.x + b.size.x * right, b.min.y + b.size.y * top, b.max.z));
        return solid;
    }

    static Vector2 PushCircle(Vector2 point, Vector2 other, float gap)
    {
        Vector2 away = point - other;
        if (away.sqrMagnitude < 0.0001f) away = Vector2.down;
        if (away.magnitude < gap)
            point += away.normalized * (gap - away.magnitude);
        return point;
    }

    static Vector2 PushRect(Vector2 point, Bounds box, float pad)
    {
        float minX = box.min.x - pad;
        float maxX = box.max.x + pad;
        float minY = box.min.y - pad;
        float maxY = box.max.y + pad;
        if (point.x <= minX || point.x >= maxX || point.y <= minY || point.y >= maxY) return point;
        float left = point.x - minX;
        float right = maxX - point.x;
        float down = point.y - minY;
        float up = maxY - point.y;
        float nearest = Mathf.Min(Mathf.Min(left, right), Mathf.Min(down, up));
        if (nearest == left) point.x = minX;
        else if (nearest == right) point.x = maxX;
        else if (nearest == down) point.y = minY;
        else point.y = maxY;
        return point;
    }

    void PushOut(Vector3 other, float gap)
    {
        Vector2 away = (Vector2)transform.position - (Vector2)other;
        if (away.sqrMagnitude < 0.0001f) away = Vector2.left;
        if (away.magnitude < gap)
            transform.position += (Vector3)(away.normalized * (gap - away.magnitude));
    }

    static int LoopFrame(int tick, int count, string anim, string dir)
    {
        if (count <= 1) return 0;
        return tick % count;
    }

    public void ApplyStartingCharacterLocation()
    {
        ApplyStartingCharacterLocation(null);
    }

    public void ApplyStartingCharacterLocation(YardSave.Slot saved)
    {
        YardCharacterData.Choice ch = YardCharacterData.Active;
        if (ch == null) return;
        YardSkills.ApplyStartingLevels(ch.skillLevels);
        YardCharacterData.SpawnAreaDef area = YardCharacterData.FindSpawnArea(ch.spawnAreaId);
        if (area != null && area.offsetTiles.sqrMagnitude > 0.01f)
        {
            float t = Mathf.Max(0.0001f, YardFit.TileWorld());
            Vector3 target = transform.position + new Vector3(area.offsetTiles.x * t, area.offsetTiles.y * t, 0f);
            if (YardChunks.Current != null && saved != null)
            {
                int savedSeed;
                int generator;
                YardSave.ResolveWorldSeed(saved, out savedSeed, out generator);
                transform.position = YardChunks.Current.FindCharacterSpawn(transform.position, target, savedSeed, generator == YardWorldGen.BiomeGenerator);
            }
            else if (YardChunks.Current != null)
                transform.position = YardChunks.Current.FindCharacterSpawn(transform.position, target);
            else
                transform.position = target;
        }
        if (area != null && area.offsetTiles.sqrMagnitude > 0.01f)
        {
            float t = Mathf.Max(0.0001f, YardFit.TileWorld());
            YardCharacterData.hasStartingPoint = true;
            YardCharacterData.startingPoint = new Vector2(transform.position.x, transform.position.y - t);
            if (YardChunks.Current != null) YardChunks.Current.ClearSafeAreaSpawns();
        }
        if (!string.IsNullOrEmpty(ch.openingStory))
            YardHud.ShowMessage(ch.openingStory);
        YardCharacterData.MarkNewCharacterApplied();
    }

    public void RestoreState(bool hasPos, Vector2 pos, float health, float thirst, float hunger, float gameMinutes)
    {
        if (hasPos)
        {
            // The saved position is from gameplay, which keeps the player's feet
            // (below the body's center) inside the map. Restore it exactly.
            transform.position = new Vector3(pos.x, pos.y, transform.position.z);
        }
        hp = Mathf.Clamp(health, 0f, maxHealth);
        Health = hp <= 0f ? 0 : Mathf.CeilToInt(hp);
        YardTime.Set("thirst", thirst);
        YardTime.Set("hunger", hunger);
        seenMinutes = gameMinutes;
    }

    public Vector2 AimDirection()
    {
        return aim.sqrMagnitude > 0.001f ? aim.normalized : Vector2.down;
    }

    public void Hit(int amount)
    {
        if (Health <= 0) return;
        Health = Mathf.Max(0, Health - amount);
        if (amount > 0) YardClean.OnCombatHit();
        hp = Health;
        hurt = 0.15f;
        // A heavy combat hit can cause a wound (YardWounds). Hunger, thirst, and bleeding use LoseHealth instead.
        if (YardWounds.Current != null) YardWounds.Current.OnCombatHit(amount, Alive);
    }

    // Health loss that is not a combat hit (bleeding). Never causes a wound.
    public void LoseHealth(float amount)
    {
        if (Health <= 0 || amount <= 0f) return;
        hp = Mathf.Max(0f, hp - amount);
        Health = Mathf.CeilToInt(hp);
        if (Health <= 0)
        {
            Health = 0;
            hp = 0f;
        }
    }

    // Combat damage only. Hunger and thirst drain health separately and ignore defense.
    // Returns the damage that remains after blocking, for wounds to check.
    public int CombatHit(int amount, Vector2 attackerPosition)
    {
        if (Health <= 0 || YardSleep.IsSafeInShelter) return 0;
        int remaining = EnsureDefense().ResolveCombat(amount, attackerPosition);
        // Worn armor reduces the damage left after blocking (card/armor).
        remaining = YardArmor.ReduceDamage(remaining);
        if (remaining > 0 || (amount > 0 && remaining == amount)) Hit(remaining);
        if (!Alive) EnsureDefense().Refresh();
        return remaining;
    }

    // Wake up after dying with the tuned health, thirst, and hunger.
    public void Revive(int health, int thirst, int hunger)
    {
        Health = Mathf.Clamp(health, 1, maxHealth);
        hp = Health;
        hurt = 0f;
        attackT = 0f;
        YardTime.Change("thirst", Mathf.Clamp(thirst, 0, maxThirst) - YardTime.Get("thirst"));
        YardTime.Change("hunger", Mathf.Clamp(hunger, 0, maxHunger) - YardTime.Get("hunger"));
        if (YardWarmth.Current != null) YardWarmth.Current.ResetToStart();
        if (YardClean.Current != null) YardClean.Current.ResetToStart();
        if (YardMind.Current != null) YardMind.Current.ResetToStart();
        if (body != null) body.color = Color.white;
    }

    public bool Heal(int amount)
    {
        if (!Alive || amount <= 0 || Health >= maxHealth) return false;
        Health = Mathf.Min(maxHealth, Health + amount);
        hp = Health;
        return true;
    }

    public bool Drink(int amount)
    {
        if (!Alive || amount <= 0 || Thirst >= maxThirst) return false;
        YardTime.Change("thirst", amount);
        return true;
    }

    public bool Eat(int amount)
    {
        if (!Alive || amount <= 0 || Hunger >= maxHunger) return false;
        YardTime.Change("hunger", amount);
        return true;
    }

    void OnThirst(float value, float max)
    {
        Thirst = Mathf.RoundToInt(value);
    }

    void OnHunger(float value, float max)
    {
        Hunger = Mathf.RoundToInt(value);
        if (Stamina != null) Stamina.RefreshMaximum();
    }

    void OnSleep(float value, float max)
    {
        Sleep = value;
    }

    // Non-combat health drain (such as freezing at 0 warmth). Ignores defense and combat hit effects.
    public void DrainHealth(float amount)
    {
        if (!Alive || amount <= 0f) return;
        hp = Mathf.Max(0f, hp - amount);
        Health = hp <= 0f ? 0 : Mathf.CeilToInt(hp);
        if (Health <= 0)
        {
            Health = 0;
            hp = 0f;
        }
    }

    // Health restored by sleeping. Uses the fractional health so small amounts are not lost.
    public void RestFromSleep(float amount)
    {
        if (!Alive || amount <= 0f || hp >= maxHealth) return;
        hp = Mathf.Min(maxHealth, hp + amount);
        Health = Mathf.CeilToInt(hp);
    }

    // At 10 or below, health lasts three game days. Either need being that low is enough.
    // Both empty is one and a half times that drain.
    void DrainNeeds()
    {
        if (!Alive) return;
        YardTime clock = YardTime.Current;
        if (clock == null) return;
        float now = clock.GameMinutes;
        if (seenMinutes < 0f)
        {
            seenMinutes = now;
            hp = Health;
            return;
        }
        float delta = now - seenMinutes;
        seenMinutes = now;
        if (delta <= 0f) return;
        YardTuning.SurvivalGroup survival = YardTuning.Current.survival;
        // Use exact values so damage starts at the same point as the red HUD warning.
        float hunger = YardTime.Get("hunger");
        float thirst = YardTime.Get("thirst");
        float fraction = survival.starvationThreshold / 100f;
        bool starving = hunger <= maxHunger * fraction + 0.0001f;
        bool dehydrated = thirst <= maxThirst * fraction + 0.0001f;
        float rate = 0f;
        if (starving || dehydrated)
        {
            rate = maxHealth / (survival.starvationDays * 1440f);
            if (Hunger <= 0 && Thirst <= 0) rate *= survival.bothEmptyMultiplier;
        }
        if (Exhausted && !YardSleep.IsSleeping)
            rate += Mathf.Max(0f, YardTuning.Current.sleep.exhaustedHealthDrainPerHour) / 60f;
        if (rate <= 0f) return;
        hp -= delta * rate;
        if (hp < 0f) hp = 0f;
        Health = Mathf.CeilToInt(hp);
        if (Health <= 0)
        {
            Health = 0;
            hp = 0f;
        }
    }

#if UNITY_EDITOR
    void OnEnable()
    {
        if (Application.isPlaying) return;
        UnityEditor.EditorApplication.delayCall += ApplyEditorSprite;
    }

    void ApplyEditorSprite()
    {
        if (this == null || Application.isPlaying) return;
        if (body == null)
        {
            Transform visualT = transform.Find("Visual");
            body = visualT != null ? visualT.GetComponent<SpriteRenderer>() : GetComponent<SpriteRenderer>();
        }
        if (body == null) return;
        PixelLibrary.Load();
        Sprite[] set = PixelLibrary.Clip("walk", "south");
        if (set.Length == 0 || body.sprite == set[0]) return;
        body.sprite = set[0];
        UnityEditor.EditorUtility.SetDirty(body);
    }
#endif
}
