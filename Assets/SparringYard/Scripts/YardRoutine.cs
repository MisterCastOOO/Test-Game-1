using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Reusable daily routine component for townsfolk NPCs driven by YardTime.
// Supports Sleep, Wander, Work, and Eat schedule blocks, schedule staggering,
// waypoint walking, routine interruption/resumption, time-skip snapping, and saving.
public partial class YardRoutine : MonoBehaviour
{
    public enum Activity
    {
        Sleep = 0,
        Wander = 1,
        Work = 2,
        Eat = 3
    }

    public class ScheduleEntry
    {
        public float startMinutes; // minutes since midnight (0..1440)
        public float endMinutes;   // minutes since midnight (0..1440)
        public Activity activity;
        public Vector2 destination;
    }

    public static readonly List<YardRoutine> ActiveNpcs = new List<YardRoutine>();

    string npcId;
    string displayName;
    float staggerMinutes;
    Vector2 homePos;
    Vector2 workPos;
    Vector2 mealPos;
    Vector2 plazaPos;
    readonly List<ScheduleEntry> schedule = new List<ScheduleEntry>();

    Activity currentActivity = Activity.Sleep;
    bool hiddenAtHome;
    bool atDestination;
    float interruptLeft;
    float seenGameMinutes = -1f;
    float wanderTimer;
    Vector2 wanderTarget;

    SpriteRenderer body;
    TextMesh label;
    MeshRenderer labelRend;

    public string NpcId { get { return npcId; } }
    public string DisplayName { get { return displayName; } }
    public Activity CurrentActivity { get { return currentActivity; } }
    public bool IsHiddenAtHome { get { return hiddenAtHome; } }
    public bool IsInterrupted { get { return interruptLeft > 0f; } }
    public bool IsMoving { get { return cozyMoving; } }
    public Vector2 FacingDir { get { return cozyFacing; } }
    bool cozyMoving;
    Vector2 cozyFacing = Vector2.down;

    // Reusable availability hook for future shop hours & witnessing systems.
    public bool IsAtWorkplace
    {
        get { return !hiddenAtHome && !IsInterrupted && currentActivity == Activity.Work && atDestination; }
    }

    void OnEnable()
    {
        if (!ActiveNpcs.Contains(this)) ActiveNpcs.Add(this);
    }

    void OnDisable()
    {
        ActiveNpcs.Remove(this);
    }

    public void Configure(string id, string name, Color tunicColor, float stagger, Vector2 home, Vector2 work, Vector2 meal, Vector2 plaza)
    {
        npcId = id;
        displayName = name;
        staggerMinutes = stagger;
        homePos = home;
        workPos = work;
        mealPos = meal;
        plazaPos = plaza;

        BuildDefaultSchedule();

        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        body = gameObject.AddComponent<SpriteRenderer>();
        body.sprite = MakeNpcSprite(tunicColor);
        YardCozyArt.AttachRoutineNpc(gameObject, this, "villager");
        transform.localScale = new Vector3(tile * 0.9f, tile * 0.9f, 1f);

        var lblGo = new GameObject("Label");
        lblGo.transform.SetParent(transform, false);
        lblGo.transform.localPosition = new Vector3(0f, 0.72f, 0f);
        lblGo.transform.localScale = Vector3.one;
        label = lblGo.AddComponent<TextMesh>();
        YardRoutineTown.SetupLabel(label);
        label.alignment = TextAlignment.Center;
        label.anchor = TextAnchor.LowerCenter;
        label.fontSize = 36;
        label.color = new Color(0.98f, 0.95f, 0.86f, 1f);
        labelRend = lblGo.GetComponent<MeshRenderer>();
        if (labelRend != null) labelRend.sortingOrder = Mathf.Max(8000, YardFit.FootOrder(transform.position.y) + 1);

        float now = YardTime.Current != null ? YardTime.Current.GameMinutes : YardTuning.Current.time.startHour * 60f;
        seenGameMinutes = now;
        SnapToTime(now);
    }

    void BuildDefaultSchedule()
    {
        schedule.Clear();
        YardTuning.RoutineGroup t = Tuning();
        float wake = ClampDay(t.wakeHour * 60f + staggerMinutes);
        float workStart = ClampDay(t.workStartHour * 60f + staggerMinutes);
        float lunchStart = ClampDay(t.lunchStartHour * 60f + staggerMinutes);
        float lunchEnd = ClampDay(t.lunchEndHour * 60f + staggerMinutes);
        float workEnd = ClampDay(t.workEndHour * 60f + staggerMinutes);
        float supperEnd = ClampDay(t.supperEndHour * 60f + staggerMinutes);
        float sleepStart = ClampDay(t.sleepHour * 60f + staggerMinutes);

        schedule.Add(new ScheduleEntry { startMinutes = 0f, endMinutes = wake, activity = Activity.Sleep, destination = homePos });
        schedule.Add(new ScheduleEntry { startMinutes = wake, endMinutes = workStart, activity = Activity.Wander, destination = plazaPos });
        schedule.Add(new ScheduleEntry { startMinutes = workStart, endMinutes = lunchStart, activity = Activity.Work, destination = workPos });
        schedule.Add(new ScheduleEntry { startMinutes = lunchStart, endMinutes = lunchEnd, activity = Activity.Eat, destination = mealPos });
        schedule.Add(new ScheduleEntry { startMinutes = lunchEnd, endMinutes = workEnd, activity = Activity.Work, destination = workPos });
        schedule.Add(new ScheduleEntry { startMinutes = workEnd, endMinutes = supperEnd, activity = Activity.Eat, destination = mealPos });
        schedule.Add(new ScheduleEntry { startMinutes = supperEnd, endMinutes = sleepStart, activity = Activity.Wander, destination = plazaPos });
        schedule.Add(new ScheduleEntry { startMinutes = sleepStart, endMinutes = 1440f, activity = Activity.Sleep, destination = homePos });
    }

    // Allows future crime/guard systems to pause an NPC's routine briefly; resumes automatically.
    public void Interrupt(float seconds)
    {
        interruptLeft = Mathf.Max(interruptLeft, Mathf.Max(0f, seconds));
    }

    public void ResumeRoutine()
    {
        interruptLeft = 0f;
    }

    readonly List<Vector2> path = new List<Vector2>();
    int pathIndex;
    Vector2 pathTarget;
    float retryPath;

    public float RoutineMinutes
    {
        get
        {
            float now = YardTime.Current != null ? YardTime.Current.GameMinutes : seenGameMinutes;
            return Mathf.Max(seenGameMinutes, now);
        }
    }

    public void TimeSkipped(float minutes)
    {
        if (!YardTuning.ForestOnly.npcs || YardTime.Current == null || minutes <= 0f) return;
        float now = YardTime.Current.GameMinutes;
        if (now <= seenGameMinutes) return;
        float delta = seenGameMinutes < 0f ? now : now - seenGameMinutes;
        seenGameMinutes = now;
        if (delta >= Tuning().timeSkipSnapMinutes)
            SnapToTime(now);
        else
            UpdateSchedule(now);
    }

    void UpdateSchedule(float minutes)
    {
        ScheduleEntry entry = EntryForGameMinutes(minutes);
        if (entry == null) return;
        if (entry.activity != currentActivity)
        {
            currentActivity = entry.activity;
            atDestination = false;
            path.Clear();
            pathIndex = 0;
            retryPath = 0f;
            if (currentActivity != Activity.Sleep)
                SetHidden(false);
        }
        else if (currentActivity == Activity.Wander && lastDestination != entry.destination)
        {
            atDestination = false;
            path.Clear();
            pathIndex = 0;
        }
        lastDestination = entry.destination;
    }

    Vector2 lastDestination;

    void Update()
    {
        if (!YardTuning.ForestOnly.npcs) return;
        if (YardTime.Current == null) return;

        float now = YardTime.Current.GameMinutes;
        if (seenGameMinutes < 0f)
        {
            seenGameMinutes = now;
            SnapToTime(now);
            return;
        }

        float delta = now - seenGameMinutes;
        // Keep the furthest time reached, so moving the clock backward and forward
        // again neither reverses the routine nor repeats a previous jump.
        if (delta >= Tuning().timeSkipSnapMinutes)
        {
            seenGameMinutes = now;
            SnapToTime(now);
            return;
        }
        if (delta >= 0f) seenGameMinutes = now;
        if (Time.deltaTime <= 0f) return;

        if (interruptLeft > 0f)
        {
            interruptLeft = Mathf.Max(0f, interruptLeft - Time.deltaTime);
            path.Clear();
            UpdateVisuals();
            return;
        }

        UpdateSchedule(seenGameMinutes);
        ScheduleEntry entry = EntryForGameMinutes(seenGameMinutes);
        if (entry == null) return;

        if (hiddenAtHome && currentActivity == Activity.Sleep)
        {
            UpdateVisuals();
            return;
        }

        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        IYardNpcNavigation town = Nav;
        YardTuning.RoutineGroup t = Tuning();
        Vector2 target = entry.destination;
        if (currentActivity == Activity.Wander && atDestination)
        {
            wanderTimer -= Time.deltaTime;
            if (wanderTimer <= 0f)
            {
                wanderTimer = Random.Range(t.wanderMinSeconds, Mathf.Max(t.wanderMinSeconds, t.wanderMaxSeconds));
                float r = tile * t.wanderRadiusTiles;
                Vector2 candidate = plazaPos + new Vector2(Random.Range(-r, r), Random.Range(-r, r));
                wanderTarget = town == null || town.ClearLine(transform.position, candidate)
                    ? candidate : (Vector2)transform.position;
                if (town != null && town.IsBlocked(wanderTarget)) wanderTarget = plazaPos;
            }
            target = wanderTarget;
        }

        Vector2 pos = transform.position;
        float movement = tile * Mathf.Max(0f, t.walkTilesPerSecond) * Time.deltaTime;
        Vector2 next = pos;
        if (town == null)
        {
            next = Vector2.MoveTowards(pos, target, movement);
        }
        else
        {
            retryPath -= Time.deltaTime;
            if ((path.Count == 0 || pathTarget != target) && Vector2.Distance(pos, target) > 0.0001f)
            {
                if (retryPath <= 0f || pathTarget != target)
                {
                    // Use the square as a shared waypoint when it lies roughly along the route.
                    Vector2 route = target;
                    float directDist = Vector2.Distance(pos, target);
                    float toPlaza = Vector2.Distance(pos, plazaPos);
                    if (directDist > tile * t.plazaRouteDistanceTiles &&
                        toPlaza > tile * t.plazaWaypointRadiusTiles &&
                        Vector2.Distance(target, plazaPos) > tile * t.plazaWaypointRadiusTiles &&
                        toPlaza < directDist && !viaPlazaCompleted(target))
                    {
                        route = plazaPos;
                    }

                    bool found = town.FindPath(pos, route, path);
                    if (found && route != target)
                    {
                        var rest = new List<Vector2>();
                        if (town.FindPath(route, target, rest)) path.AddRange(rest);
                        else
                        {
                            found = town.FindPath(pos, target, path);
                        }
                    }
                    pathIndex = 0;
                    pathTarget = target;
                    plazaRouteTarget = target;
                    hasPlazaRoute = true;
                    if (!found)
                    {
                        path.Clear();
                        retryPath = t.pathRetrySeconds;
                    }
                }
            }
            else if (pathTarget != target)
            {
                path.Clear();
                pathIndex = 0;
            }

            while (movement > 0f && pathIndex < path.Count)
            {
                Vector2 waypoint = path[pathIndex];
                float distance = Vector2.Distance(next, waypoint);
                Vector2 candidate = Vector2.MoveTowards(next, waypoint, movement);
                if (town.IsBlocked(candidate))
                {
                    path.Clear();
                    pathIndex = 0;
                    retryPath = t.pathRetrySeconds;
                    break;
                }
                next = candidate;
                if (distance <= movement)
                {
                    movement -= distance;
                    pathIndex++;
                }
                else movement = 0f;
            }
        }
        Vector2 moveDelta = next - pos;
        cozyMoving = moveDelta.sqrMagnitude > 0.000001f;
        if (cozyMoving) cozyFacing = moveDelta.normalized;
        transform.position = new Vector3(next.x, next.y, 0f);

        if (Vector2.Distance(next, target) <= tile * t.arrivalRadiusTiles)
        {
            atDestination = true;
            if (currentActivity == Activity.Wander && wanderTimer <= 0f)
            {
                wanderTarget = target;
                wanderTimer = Random.Range(t.wanderMinSeconds, Mathf.Max(t.wanderMinSeconds, t.wanderMaxSeconds));
            }
            if (currentActivity == Activity.Sleep)
                SetHidden(true);
        }

        UpdateVisuals();
    }

    Vector2 plazaRouteTarget;
    bool hasPlazaRoute;

    bool viaPlazaCompleted(Vector2 target)
    {
        return hasPlazaRoute && plazaRouteTarget == target;
    }

    public void SnapToTime(float gameMinutes)
    {
        ScheduleEntry entry = EntryForGameMinutes(gameMinutes);
        if (entry == null) return;
        seenGameMinutes = gameMinutes;
        currentActivity = entry.activity;
        lastDestination = entry.destination;
        atDestination = true;
        wanderTarget = entry.destination;
        wanderTimer = 0f;
        path.Clear();
        pathIndex = 0;
        retryPath = 0f;
        hasPlazaRoute = false;
        interruptLeft = 0f;
        transform.position = new Vector3(entry.destination.x, entry.destination.y, 0f);
        SetHidden(currentActivity == Activity.Sleep);
        UpdateVisuals();
    }

    void SetHidden(bool hide)
    {
        hiddenAtHome = hide;
        if (body != null) body.enabled = !hide;
        if (label != null) label.gameObject.SetActive(!hide);
    }

    void UpdateVisuals()
    {
        if (body != null && !hiddenAtHome)
            body.sortingOrder = YardFit.FootOrder(transform.position.y - Mathf.Max(0.0001f, YardFit.TileWorld()) * Tuning().npcFootOffsetTiles);
        if (label != null && !hiddenAtHome)
        {
            string actText = ActivityLabel(currentActivity);
            if (IsInterrupted) actText = "Interrupted";
            else if (!atDestination) actText = "Heading to " + DestinationLabel(currentActivity);
            label.text = displayName + "\n(" + actText + ")";
            if (labelRend != null) labelRend.sortingOrder = Mathf.Max(8000, YardFit.FootOrder(transform.position.y) + 1);
        }
    }

    public void CollectLabel(List<YardRoutineTown.PlaceholderLabel> list)
    {
        if (label == null || labelRend == null) return;
        labelEntry.text = label;
        labelEntry.renderer = labelRend;
        labelEntry.owner = transform;
        if (!labelBaseSaved)
        {
            labelEntry.basePosition = label.transform.localPosition;
            labelBaseSaved = true;
        }
        labelRend.enabled = false;
        if (!hiddenAtHome) list.Add(labelEntry);
    }

    readonly YardRoutineTown.PlaceholderLabel labelEntry = new YardRoutineTown.PlaceholderLabel();
    bool labelBaseSaved;

    ScheduleEntry EntryForGameMinutes(float gameMinutes)
    {
        float minuteOfDay = gameMinutes - Mathf.Floor(gameMinutes / 1440f) * 1440f;
        for (int i = 0; i < schedule.Count; i++)
        {
            if (minuteOfDay >= schedule[i].startMinutes && minuteOfDay < schedule[i].endMinutes)
                return schedule[i];
        }
        return schedule.Count > 0 ? schedule[schedule.Count - 1] : null;
    }

    public YardSave.NpcRoutineData Capture()
    {
        // Synchronize explicit time changes even if saving happens before the next Update.
        if (YardTime.Current != null && YardTime.Current.GameMinutes > seenGameMinutes)
            TimeSkipped(YardTime.Current.GameMinutes - seenGameMinutes);
        return new YardSave.NpcRoutineData
        {
            npcId = npcId,
            x = transform.position.x,
            y = transform.position.y,
            activity = (int)currentActivity,
            staggerMinutes = staggerMinutes,
            hiddenAtHome = hiddenAtHome,
            hasRoutineState = true,
            routineMinutes = RoutineMinutes,
            atDestination = atDestination,
            wanderX = wanderTarget.x,
            wanderY = wanderTarget.y,
            interruptLeft = interruptLeft
        };
    }

    public void ApplySaved(YardSave.NpcRoutineData data, float currentGameMinutes)
    {
        if (data == null)
        {
            SnapToTime(currentGameMinutes);
            return;
        }
        if (!float.IsNaN(data.staggerMinutes) && !float.IsInfinity(data.staggerMinutes))
            staggerMinutes = Mathf.Clamp(data.staggerMinutes, 0f, 30f);
        BuildDefaultSchedule();

        float effective = currentGameMinutes;
        if (data.hasRoutineState && !float.IsNaN(data.routineMinutes) && !float.IsInfinity(data.routineMinutes))
            effective = Mathf.Max(effective, data.routineMinutes);
        SnapToTime(effective);

        ScheduleEntry entry = EntryForGameMinutes(effective);
        if (entry == null || !data.hasRoutineState || data.activity != (int)entry.activity) return;

        Vector2 savedPos = new Vector2(data.x, data.y);
        IYardNpcNavigation town = Nav;
        if (town != null && town.IsBlocked(savedPos)) return;

        // Continue walking from the saved position toward the destination for this time.
        transform.position = new Vector3(savedPos.x, savedPos.y, 0f);
        atDestination = data.atDestination;
        wanderTarget = new Vector2(data.wanderX, data.wanderY);
        if (town != null && town.IsBlocked(wanderTarget)) wanderTarget = entry.destination;
        hiddenAtHome = currentActivity == Activity.Sleep && data.hiddenAtHome;
        SetHidden(hiddenAtHome);
        interruptLeft = !float.IsNaN(data.interruptLeft) && !float.IsInfinity(data.interruptLeft)
            ? Mathf.Max(0f, data.interruptLeft) : 0f;
        UpdateVisuals();
    }

    static float ClampDay(float m) { return Mathf.Clamp(m, 0f, 1439f); }

    static string ActivityLabel(Activity a)
    {
        switch (a)
        {
            case Activity.Sleep: return "Sleeping";
            case Activity.Wander: return "Wandering";
            case Activity.Work: return "Working";
            case Activity.Eat: return "Eating";
            default: return "Idle";
        }
    }

    static string DestinationLabel(Activity a)
    {
        switch (a)
        {
            case Activity.Sleep: return "home";
            case Activity.Wander: return "square";
            case Activity.Work: return "work";
            case Activity.Eat: return "meal spot";
            default: return "town";
        }
    }

    static YardTuning.RoutineGroup Tuning()
    {
        return YardTuning.Current.routines != null ? YardTuning.Current.routines : new YardTuning.RoutineGroup();
    }

    // Generated towns give their townsfolk their own walking space. Other NPCs use the temporary town.
    IYardNpcNavigation customNav;
    public void SetNavigation(IYardNpcNavigation nav) { customNav = nav; }
    IYardNpcNavigation Nav { get { return customNav ?? YardRoutineTown.Current; } }

    static Sprite MakeNpcSprite(Color tunic)
    {
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color skin = new Color(0.92f, 0.78f, 0.64f);
        Color hair = new Color(0.28f, 0.18f, 0.12f);
        Color boots = new Color(0.24f, 0.16f, 0.10f);
        Color outline = new Color(0.12f, 0.10f, 0.08f);

        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                tex.SetPixel(x, y, clear);

        // Head
        for (int y = 10; y <= 14; y++)
            for (int x = 6; x <= 9; x++)
                tex.SetPixel(x, y, y >= 13 ? hair : skin);
        // Body tunic
        for (int y = 4; y <= 9; y++)
            for (int x = 5; x <= 10; x++)
                tex.SetPixel(x, y, (x == 5 || x == 10) ? outline : tunic);
        // Legs / boots
        for (int y = 1; y <= 3; y++)
        {
            tex.SetPixel(6, y, boots);
            tex.SetPixel(9, y, boots);
        }

        tex.Apply();
        if (YardRoutineTown.Current != null) YardRoutineTown.Current.Own(tex);
        Sprite result = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
        if (YardRoutineTown.Current != null) YardRoutineTown.Current.Own(result);
        return result;
    }
}

// Spawns the three placeholder townsfolk (two stallkeepers and one blacksmith) and their
// temporary home/workplace/meal markers near the starter clearing so routines are testable.
// Walking space used by NPC routines.
public interface IYardNpcNavigation
{
    bool IsBlocked(Vector2 p);
    bool ClearLine(Vector2 a, Vector2 b);
    bool FindPath(Vector2 from, Vector2 to, List<Vector2> path);
}

public partial class YardRoutineTown : MonoBehaviour, IYardNpcNavigation
{
    public static YardRoutineTown Current;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (YardSave.InMenu())
        {
            YardRoutine.ActiveNpcs.Clear();
            return;
        }
        if (scene.name != YardSave.YardScene) return;
        if (!YardTuning.ForestOnly.npcs) return;
        if (Object.FindObjectOfType<YardRoutineTown>() != null) return;
        new GameObject("YardRoutineTown").AddComponent<YardRoutineTown>();
    }

    void Awake()
    {
        Current = this;
    }

    bool initialized;
    Vector2 townOrigin;

    void SpawnPlaceholderTown(bool hasOrigin, Vector2 savedOrigin)
    {
        if (!YardTuning.ForestOnly.npcs) return;
        gridBlocked = null;
        gridReached = null;
        BuildNavigation(hasOrigin, savedOrigin);
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        YardTuning.RoutineGroup t = YardTuning.Current.routines != null ? YardTuning.Current.routines : new YardTuning.RoutineGroup();

        // Temporary town layout east of the starter clearing, moved to dry ground if needed.
        Vector2 origin = townOrigin;
        Vector2 plaza = PlaceDestination(origin, false);
        ConnectPlaza(plaza);
        Vector2 mealSpot = PlaceDestination(origin + new Vector2(0f, 3.5f * tile), true);

        Vector2 stallA = PlaceDestination(origin + new Vector2(-3.5f * tile, 1.5f * tile), true);
        Vector2 stallB = PlaceDestination(origin + new Vector2(3.5f * tile, 1.5f * tile), true);
        Vector2 forge = PlaceDestination(origin + new Vector2(0f, -3.5f * tile), true);

        Vector2 homeA = PlaceDestination(origin + new Vector2(-5.5f * tile, -2.5f * tile), true);
        Vector2 homeB = PlaceDestination(origin + new Vector2(5.5f * tile, -2.5f * tile), true);
        Vector2 homeC = PlaceDestination(origin + new Vector2(5.5f * tile, 4.5f * tile), true);

        SpawnMarker("Meal Spot (Tavern)", mealSpot, new Color(0.68f, 0.44f, 0.22f, 0.85f), tile);
        SpawnMarker("Market Stall A", stallA, new Color(0.32f, 0.56f, 0.36f, 0.85f), tile);
        SpawnMarker("Market Stall B", stallB, new Color(0.30f, 0.48f, 0.68f, 0.85f), tile);
        SpawnMarker("Blacksmith Forge", forge, new Color(0.46f, 0.36f, 0.34f, 0.85f), tile);
        SpawnMarker("Ada's Home", homeA, new Color(0.44f, 0.36f, 0.26f, 0.85f), tile);
        SpawnMarker("Bram's Home", homeB, new Color(0.44f, 0.36f, 0.26f, 0.85f), tile);
        SpawnMarker("Corin's Home", homeC, new Color(0.44f, 0.36f, 0.26f, 0.85f), tile);

        float maxStagger = Mathf.Clamp(t.maxStaggerMinutes, 0f, 30f);
        SpawnNpc("npc_ada", "Stallkeeper Ada", new Color(0.28f, 0.62f, 0.34f), 0f, homeA, stallA, PlaceDestination(mealSpot + new Vector2(-0.8f * tile, 0f), false), plaza);
        SpawnNpc("npc_bram", "Stallkeeper Bram", new Color(0.28f, 0.48f, 0.74f), maxStagger * 0.5f, homeB, stallB, PlaceDestination(mealSpot + new Vector2(0.8f * tile, 0f), false), plaza);
        SpawnNpc("npc_corin", "Blacksmith Corin", new Color(0.68f, 0.32f, 0.24f), maxStagger, homeC, forge, PlaceDestination(mealSpot + new Vector2(0f, -0.7f * tile), false), plaza);
    }

    public static void SetupLabel(TextMesh text)
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (font != null) text.font = font;
        text.characterSize = T.labelCharacterSize;
    }

    void SpawnNpc(string id, string name, Color color, float stagger, Vector2 home, Vector2 work, Vector2 meal, Vector2 plaza)
    {
        var go = new GameObject("NPC_" + id);
        go.transform.SetParent(transform, false);
        YardRoutine npc = go.AddComponent<YardRoutine>();
        npc.Configure(id, name, color, stagger, home, work, meal, plaza);
    }

    void SpawnMarker(string caption, Vector2 pos, Color color, float tile)
    {
        var go = new GameObject("Marker_" + caption);
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);
        go.transform.localScale = new Vector3(tile * 1.1f, tile * 1.1f, 1f);

        var sr = go.AddComponent<SpriteRenderer>();
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Color edge = new Color(color.r * 0.65f, color.g * 0.65f, color.b * 0.65f, 0.95f);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                tex.SetPixel(x, y, (x == 0 || y == 0 || x == 15 || y == 15) ? edge : color);
        tex.Apply();
        sr.sprite = Own(Sprite.Create(Own(tex), new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f));
        sr.sortingOrder = -12;

        var lblGo = new GameObject("Caption");
        lblGo.transform.SetParent(go.transform, false);
        lblGo.transform.localPosition = new Vector3(0f, -0.62f, 0f);
        lblGo.transform.localScale = Vector3.one;
        var tm = lblGo.AddComponent<TextMesh>();
        SetupLabel(tm);
        tm.text = caption;
        tm.alignment = TextAlignment.Center;
        tm.anchor = TextAnchor.UpperCenter;
        tm.fontSize = 32;
        tm.color = new Color(0.92f, 0.88f, 0.78f, 0.9f);
        var rend = lblGo.GetComponent<MeshRenderer>();
        if (rend != null) rend.sortingOrder = Mathf.Max(8000, YardFit.FootOrder(pos.y) + 1);
        markerLabels.Add(new PlaceholderLabel { text = tm, renderer = rend, owner = go.transform, basePosition = lblGo.transform.localPosition });
        if (rend != null) rend.enabled = false;
    }

    public static List<YardSave.NpcRoutineData> CaptureAll()
    {
        if (Current != null) Current.TryInitialize();
        var list = new List<YardSave.NpcRoutineData>();
        for (int i = 0; i < YardRoutine.ActiveNpcs.Count; i++)
            if (YardRoutine.ActiveNpcs[i] != null)
                list.Add(YardRoutine.ActiveNpcs[i].Capture());
        return list;
    }

    public static void RestoreAll(List<YardSave.NpcRoutineData> saved, float currentGameMinutes)
    {
        for (int i = 0; i < YardRoutine.ActiveNpcs.Count; i++)
        {
            YardRoutine npc = YardRoutine.ActiveNpcs[i];
            if (npc == null) continue;
            YardSave.NpcRoutineData match = null;
            if (saved != null)
                for (int j = 0; j < saved.Count; j++)
                    if (saved[j] != null && saved[j].npcId == npc.NpcId) { match = saved[j]; break; }
            if (match != null) npc.ApplySaved(match, currentGameMinutes);
            else npc.SnapToTime(currentGameMinutes);
        }
    }

    public static void CaptureTown(YardSave.Slot slot)
    {
        slot.npcRoutines = CaptureAll();
        YardGeneratedTowns.AppendSavedNpcs(slot.npcRoutines);
        if (Current != null && Current.initialized)
        {
            slot.hasNpcTown = true;
            slot.npcTownX = Current.townOrigin.x;
            slot.npcTownY = Current.townOrigin.y;
        }
    }

    public static void RestoreTown(YardSave.Slot slot, float minutes)
    {
        if (!YardTuning.ForestOnly.npcs)
        {
            YardGeneratedTowns.LoadSavedNpcs(slot != null ? slot.npcRoutines : null);
            return;
        }
        YardRoutineTown town = Current;
        if (town == null)
        {
            if (!YardSave.IsYard()) return;
            town = new GameObject("YardRoutineTown").AddComponent<YardRoutineTown>();
        }
        bool hasOrigin = slot.hasNpcTown &&
            !float.IsNaN(slot.npcTownX) && !float.IsNaN(slot.npcTownY) &&
            !float.IsInfinity(slot.npcTownX) && !float.IsInfinity(slot.npcTownY);
        town.RebuildTown(hasOrigin, new Vector2(slot.npcTownX, slot.npcTownY));
        YardGeneratedTowns.LoadSavedNpcs(slot.npcRoutines);
        RestoreAll(slot.npcRoutines, minutes);
    }

    struct TownObstacle
    {
        public Vector2 pos;
        public float radius;
    }

    readonly List<TownObstacle> obstacles = new List<TownObstacle>();
    readonly List<Vector2> placed = new List<Vector2>();
    bool[] gridBlocked;
    bool[] gridReached;
    int gridSize;
    int gridHalf;
    float gridStep;
    float townTile = 1f;
    float footOffset;
    int navSeed;
    bool navBiomes;

    static YardTuning.RoutineGroup T
    {
        get { return YardTuning.Current.routines != null ? YardTuning.Current.routines : new YardTuning.RoutineGroup(); }
    }

    public bool Initialized { get { return initialized; } }
    public Vector2 TownOrigin { get { return townOrigin; } }

    void Start()
    {
        TryInitialize();
    }

    void Update()
    {
        if (!initialized) TryInitialize();
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
        foreach (Sprite sprite in generatedSprites)
            if (sprite != null) Destroy(sprite);
        foreach (Texture2D tex in generatedTextures)
            if (tex != null) Destroy(tex);
    }

    readonly List<Sprite> generatedSprites = new List<Sprite>();
    readonly List<Texture2D> generatedTextures = new List<Texture2D>();

    public Texture2D Own(Texture2D tex)
    {
        generatedTextures.Add(tex);
        return tex;
    }

    public Sprite Own(Sprite sprite)
    {
        generatedSprites.Add(sprite);
        return sprite;
    }

    public void TryInitialize()
    {
        if (initialized) return;
        YardChunks chunks = YardChunks.Current;
        if (chunks != null && (!chunks.RoutineWorldReady || YardSave.PendingLoad)) return;
        initialized = true;
        SpawnPlaceholderTown(false, Vector2.zero);
    }

    void RebuildTown(bool hasOrigin, Vector2 origin)
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
        YardRoutine.ActiveNpcs.RemoveAll(n => n == null || !n.gameObject.activeSelf);
        foreach (Sprite sprite in generatedSprites)
            if (sprite != null) Destroy(sprite);
        foreach (Texture2D tex in generatedTextures)
            if (tex != null) Destroy(tex);
        generatedSprites.Clear();
        generatedTextures.Clear();
        initialized = true;
        SpawnPlaceholderTown(hasOrigin, origin);
    }

    bool WaterAt(Vector2 p)
    {
        if (!navBiomes) return false;
        YardWorldGen.Sample s = YardWorldGen.At(navSeed, p.x / townTile, (p.y - footOffset) / townTile);
        return s.water > T.maxTownWater;
    }

    Vector2 ChooseTownOrigin()
    {
        Vector2 preferred = new Vector2(T.townOriginOffsetTiles.x * townTile, T.townOriginOffsetTiles.y * townTile);
        Vector2 best = preferred;
        int bestWet = int.MaxValue;
        int search = Mathf.Clamp(T.townSearchRadiusTiles, 0, 80);
        float stride = Mathf.Max(1f, T.townSearchStepTiles);
        for (int ring = 0; ring * stride <= search; ring++)
        {
            bool found = false;
            float bestDistance = float.MaxValue;
            for (int y = -ring; y <= ring; y++)
            {
                for (int x = -ring; x <= ring; x++)
                {
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) != ring) continue;
                    Vector2 candidate = preferred + new Vector2(x * stride * townTile, y * stride * townTile);
                    if (ring > 0 && candidate.magnitude < T.townMinDistanceTiles * townTile) continue;
                    int wet = 0;
                    for (int sy = -1; sy <= 1; sy++)
                        for (int sx = -1; sx <= 1; sx++)
                            if (WaterAt(candidate + new Vector2(sx * 5.5f * townTile, sy * 4.5f * townTile)))
                                wet++;
                    float distance = x * x + y * y;
                    if (wet < bestWet || (ring > 0 && found && wet == 0 && distance < bestDistance))
                    {
                        bestWet = wet;
                        best = candidate;
                        bestDistance = distance;
                        found = wet == 0;
                    }
                }
            }
            if (bestWet == 0) break;
        }
        return best;
    }

    void BuildNavigation(bool hasOrigin, Vector2 savedOrigin)
    {
        townTile = Mathf.Max(0.0001f, YardFit.TileWorld());
        footOffset = townTile * T.npcFootOffsetTiles;
        YardChunks chunks = YardChunks.Current;
        navBiomes = chunks != null && chunks.UsesBiomes;
        navSeed = chunks != null ? chunks.WorldSeed : YardWorldGen.LegacySeed;
        townOrigin = hasOrigin ? savedOrigin : ChooseTownOrigin();

        obstacles.Clear();
        placed.Clear();
        gridStep = townTile * Mathf.Max(0.25f, T.pathGridTiles);
        float extent = Mathf.Max(8f, T.pathExtentTiles) * townTile;
        gridHalf = Mathf.CeilToInt(extent / gridStep);
        gridSize = gridHalf * 2 + 1;
        gridBlocked = new bool[gridSize * gridSize];

        if (chunks != null)
        {
            float cw = chunks.ChunkWorld();
            YardChunks.ChunkCoord min = chunks.WorldToChunk(townOrigin - Vector2.one * (extent + townTile * 2f));
            YardChunks.ChunkCoord max = chunks.WorldToChunk(townOrigin + Vector2.one * (extent + townTile * 2f));
            for (int cy = min.y; cy <= max.y; cy++)
            {
                for (int cx = min.x; cx <= max.x; cx++)
                {
                    List<YardScatter.PlannedItem> plan = YardScatter.PlanChunk(navSeed, cx, cy, cw, townTile, navBiomes);
                    foreach (YardScatter.PlannedItem item in plan)
                    {
                        float radius;
                        if (item.kind == "tree") radius = T.treeClearanceTiles;
                        else if (item.kind == "boulder") radius = T.boulderClearanceTiles;
                        else if (item.kind == "bush") radius = T.bushClearanceTiles;
                        else continue;
                        if (Mathf.Abs(item.worldPos.x - townOrigin.x) > extent + townTile * 2f ||
                            Mathf.Abs(item.worldPos.y - townOrigin.y) > extent + townTile * 2f) continue;
                        obstacles.Add(new TownObstacle { pos = item.worldPos, radius = Mathf.Max(0f, radius) * townTile });
                    }
                }
            }
        }

        obstacleBuckets.Clear();
        float bucket = townTile * 2f;
        foreach (TownObstacle obstacle in obstacles)
        {
            int x0 = Mathf.FloorToInt((obstacle.pos.x - obstacle.radius) / bucket);
            int x1 = Mathf.FloorToInt((obstacle.pos.x + obstacle.radius) / bucket);
            int y0 = Mathf.FloorToInt((obstacle.pos.y - obstacle.radius) / bucket);
            int y1 = Mathf.FloorToInt((obstacle.pos.y + obstacle.radius) / bucket);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    long key = BucketKey(x, y);
                    List<TownObstacle> list;
                    if (!obstacleBuckets.TryGetValue(key, out list))
                    {
                        list = new List<TownObstacle>();
                        obstacleBuckets[key] = list;
                    }
                    list.Add(obstacle);
                }
        }

        for (int i = 0; i < gridBlocked.Length; i++)
            gridBlocked[i] = IsBlocked(CellPoint(i));
    }

    readonly Dictionary<long, List<TownObstacle>> obstacleBuckets = new Dictionary<long, List<TownObstacle>>();

    static long BucketKey(int x, int y)
    {
        return ((long)x << 32) ^ (uint)y;
    }

    public bool IsBlocked(Vector2 p)
    {
        if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsInfinity(p.x) || float.IsInfinity(p.y)) return true;
        if (gridBlocked != null &&
            (Mathf.Abs(p.x - townOrigin.x) > gridHalf * gridStep ||
             Mathf.Abs(p.y - townOrigin.y) > gridHalf * gridStep)) return true;
        if (WaterAt(p)) return true;
        Vector2 feet = new Vector2(p.x, p.y - footOffset);
        float bucket = townTile * 2f;
        List<TownObstacle> list;
        if (obstacleBuckets.TryGetValue(BucketKey(Mathf.FloorToInt(feet.x / bucket), Mathf.FloorToInt(feet.y / bucket)), out list))
            for (int i = 0; i < list.Count; i++)
                if ((list[i].pos - feet).sqrMagnitude < list[i].radius * list[i].radius)
                    return true;
        return false;
    }

    public bool ClearLine(Vector2 a, Vector2 b)
    {
        float distance = Vector2.Distance(a, b);
        float spacing = Mathf.Max(0.05f, townTile * T.pathSampleTiles);
        int steps = Mathf.Max(1, Mathf.CeilToInt(distance / spacing));
        for (int i = 0; i <= steps; i++)
            if (IsBlocked(Vector2.Lerp(a, b, (float)i / steps))) return false;
        return true;
    }

    Vector2 CellPoint(int index)
    {
        int x = index % gridSize - gridHalf;
        int y = index / gridSize - gridHalf;
        return townOrigin + new Vector2(x * gridStep, y * gridStep);
    }

    int CellAt(Vector2 p)
    {
        int x = Mathf.RoundToInt((p.x - townOrigin.x) / gridStep) + gridHalf;
        int y = Mathf.RoundToInt((p.y - townOrigin.y) / gridStep) + gridHalf;
        if (x < 0 || y < 0 || x >= gridSize || y >= gridSize) return -1;
        return y * gridSize + x;
    }

    int Neighbor(int index, int direction)
    {
        int dx = direction == 0 ? 1 : direction == 1 ? -1 : 0;
        int dy = direction == 2 ? 1 : direction == 3 ? -1 : 0;
        int x = index % gridSize + dx;
        int y = index / gridSize + dy;
        if (x < 0 || y < 0 || x >= gridSize || y >= gridSize) return -1;
        int next = y * gridSize + x;
        if (gridBlocked[next]) return -1;
        Vector2 middle = (CellPoint(index) + CellPoint(next)) * 0.5f;
        if (IsBlocked(middle)) return -1;
        return next;
    }

    int NearestCell(Vector2 p, bool connectedOnly)
    {
        int center = CellAt(p);
        int cx = center >= 0 ? center % gridSize : gridHalf;
        int cy = center >= 0 ? center / gridSize : gridHalf;
        int best = -1;
        float bestDistance = float.MaxValue;
        for (int ring = 0; ring < gridSize; ring++)
        {
            // Every cell in this ring is at least (ring - 1) grid steps away.
            if (best >= 0 && (ring - 1) * gridStep > Mathf.Sqrt(bestDistance) && ring > 1) break;
            for (int y = cy - ring; y <= cy + ring; y++)
            {
                if (y < 0 || y >= gridSize) continue;
                for (int x = cx - ring; x <= cx + ring; x++)
                {
                    if (x < 0 || x >= gridSize) continue;
                    if (Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(y - cy)) != ring) continue;
                    int i = y * gridSize + x;
                    if (gridBlocked[i] || (connectedOnly && gridReached != null && !gridReached[i])) continue;
                    Vector2 cell = CellPoint(i);
                    float d = (cell - p).sqrMagnitude;
                    if (d >= bestDistance) continue;
                    if (!IsBlocked(p) && !ClearLine(p, cell)) continue;
                    best = i;
                    bestDistance = d;
                }
            }
        }
        return best;
    }

    void ConnectPlaza(Vector2 plaza)
    {
        gridReached = null;
        int start = NearestCell(plaza, false);
        gridReached = new bool[gridBlocked.Length];
        if (start < 0) return;
        var queue = new Queue<int>();
        queue.Enqueue(start);
        gridReached[start] = true;
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            for (int d = 0; d < 4; d++)
            {
                int n = Neighbor(i, d);
                if (n < 0 || gridReached[n]) continue;
                gridReached[n] = true;
                queue.Enqueue(n);
            }
        }
    }

    Vector2 PlaceDestination(Vector2 desired, bool separate)
    {
        int center = CellAt(desired);
        int cx = center >= 0 ? center % gridSize : gridHalf;
        int cy = center >= 0 ? center / gridSize : gridHalf;
        int best = -1;
        float bestDistance = float.MaxValue;
        float separation = townTile * T.destinationSeparationTiles;
        for (int ring = 0; ring < gridSize; ring++)
        {
            if (best >= 0 && ring > 1 && (ring - 1) * gridStep > Mathf.Sqrt(bestDistance)) break;
            for (int y = cy - ring; y <= cy + ring; y++)
            {
                if (y < 0 || y >= gridSize) continue;
                for (int x = cx - ring; x <= cx + ring; x++)
                {
                    if (x < 0 || x >= gridSize) continue;
                    if (Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(y - cy)) != ring) continue;
                    int i = y * gridSize + x;
                    if (gridBlocked[i] || (gridReached != null && !gridReached[i])) continue;
                    Vector2 cell = CellPoint(i);
                    float distance = (cell - desired).sqrMagnitude;
                    if (distance >= bestDistance) continue;
                    bool crowded = false;
                    if (separate)
                        for (int j = 0; j < placed.Count; j++)
                            if ((placed[j] - cell).sqrMagnitude < separation * separation) { crowded = true; break; }
                    if (crowded) continue;
                    best = i;
                    bestDistance = distance;
                }
            }
        }
        Vector2 result = best >= 0 ? CellPoint(best) : desired;
        if (separate) placed.Add(result);
        return result;
    }

    public bool FindPath(Vector2 from, Vector2 to, List<Vector2> path)
    {
        path.Clear();
        if (ClearLine(from, to))
        {
            path.Add(to);
            return true;
        }
        if (IsBlocked(from) || IsBlocked(to)) return false;
        int start = NearestCell(from, false);
        int end = NearestCell(to, false);
        if (start < 0 || end < 0) return false;

        var previous = new int[gridBlocked.Length];
        for (int i = 0; i < previous.Length; i++) previous[i] = -1;
        var queue = new Queue<int>();
        queue.Enqueue(start);
        previous[start] = start;
        while (queue.Count > 0 && previous[end] < 0)
        {
            int i = queue.Dequeue();
            for (int d = 0; d < 4; d++)
            {
                int n = Neighbor(i, d);
                if (n < 0 || previous[n] >= 0) continue;
                previous[n] = i;
                queue.Enqueue(n);
            }
        }
        if (previous[end] < 0) return false;

        var raw = new List<Vector2>();
        for (int i = end; i != start; i = previous[i])
            raw.Add(CellPoint(i));
        raw.Add(CellPoint(start));
        raw.Reverse();
        raw.Add(to);

        Vector2 current = from;
        int at = 0;
        while (at < raw.Count)
        {
            int farthest = at;
            // Limit lookahead to keep path smoothing inexpensive.
            int limit = Mathf.Min(raw.Count - 1, at + Mathf.Max(1, T.pathSmoothingSteps));
            for (int j = limit; j > at; j--)
            {
                if (ClearLine(current, raw[j]))
                {
                    farthest = j;
                    break;
                }
            }
            path.Add(raw[farthest]);
            current = raw[farthest];
            at = farthest + 1;
        }
        return true;
    }
}
