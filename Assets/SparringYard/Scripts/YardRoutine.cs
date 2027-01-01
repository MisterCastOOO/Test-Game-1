using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Reusable daily routine component for townsfolk NPCs driven by YardTime.
// Supports Sleep, Wander, Work, and Eat schedule blocks, schedule staggering,
// waypoint walking, routine interruption/resumption, time-skip snapping, and saving.
public class YardRoutine : MonoBehaviour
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
        transform.localScale = new Vector3(tile * 0.9f, tile * 0.9f, 1f);

        var lblGo = new GameObject("Label");
        lblGo.transform.SetParent(transform, false);
        lblGo.transform.localPosition = new Vector3(0f, 0.72f, 0f);
        lblGo.transform.localScale = Vector3.one * 0.055f;
        label = lblGo.AddComponent<TextMesh>();
        label.alignment = TextAlignment.Center;
        label.anchor = TextAnchor.LowerCenter;
        label.fontSize = 36;
        label.color = new Color(0.98f, 0.95f, 0.86f, 1f);
        labelRend = lblGo.GetComponent<MeshRenderer>();
        if (labelRend != null) labelRend.sortingOrder = 5500;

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

    void Update()
    {
        if (YardTime.Current == null) return;

        float now = YardTime.Current.GameMinutes;
        if (seenGameMinutes < 0f)
        {
            seenGameMinutes = now;
            SnapToTime(now);
            return;
        }

        float delta = now - seenGameMinutes;
        if (delta < 0f)
        {
            // Do not reverse state when the clock is moved backward with [.
            seenGameMinutes = now;
        }
        else if (delta >= Tuning().timeSkipSnapMinutes)
        {
            // Forward time skip (] or sleep): place NPC directly at the destination for the current time.
            seenGameMinutes = now;
            SnapToTime(now);
            return;
        }
        else
        {
            seenGameMinutes = now;
        }

        if (interruptLeft > 0f)
        {
            interruptLeft = Mathf.Max(0f, interruptLeft - Time.deltaTime);
            UpdateVisuals();
            return;
        }

        ScheduleEntry entry = EntryForGameMinutes(now);
        if (entry == null) return;

        if (entry.activity != currentActivity)
        {
            currentActivity = entry.activity;
            atDestination = false;
            if (currentActivity != Activity.Sleep)
                SetHidden(false);
        }

        if (hiddenAtHome && currentActivity == Activity.Sleep)
        {
            UpdateVisuals();
            return;
        }

        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        Vector2 target = entry.destination;
        if (currentActivity == Activity.Wander && atDestination)
        {
            wanderTimer -= Time.deltaTime;
            if (wanderTimer <= 0f)
            {
                wanderTimer = Random.Range(2.5f, 5.5f);
                float r = tile * Tuning().wanderRadiusTiles;
                wanderTarget = plazaPos + new Vector2(Random.Range(-r, r), Random.Range(-r, r));
            }
            target = wanderTarget;
        }

        // Route via central plaza waypoint when far from destination so NPCs walk cleanly along paths.
        Vector2 pos = transform.position;
        Vector2 stepTarget = target;
        float directDist = Vector2.Distance(pos, target);
        float toPlaza = Vector2.Distance(pos, plazaPos);
        if (directDist > tile * 4.5f && toPlaza > tile * 1.2f && Vector2.Distance(target, plazaPos) > tile * 1.2f)
        {
            // Check if walking through plaza is roughly on the way
            if (Vector2.Distance(pos, plazaPos) < directDist)
                stepTarget = plazaPos;
        }

        float speed = tile * Tuning().walkTilesPerSecond;
        Vector2 next = Vector2.MoveTowards(pos, stepTarget, speed * Time.deltaTime);
        transform.position = new Vector3(next.x, next.y, 0f);

        if (Vector2.Distance(next, target) <= tile * 0.25f)
        {
            atDestination = true;
            if (currentActivity == Activity.Wander && wanderTimer <= 0f)
            {
                wanderTarget = target;
                wanderTimer = Random.Range(2f, 4f);
            }
            if (currentActivity == Activity.Sleep)
                SetHidden(true);
        }

        UpdateVisuals();
    }

    public void SnapToTime(float gameMinutes)
    {
        ScheduleEntry entry = EntryForGameMinutes(gameMinutes);
        if (entry == null) return;
        currentActivity = entry.activity;
        atDestination = true;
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
            body.sortingOrder = YardFit.FootOrder(transform.position.y);
        if (label != null && !hiddenAtHome)
        {
            string actText = ActivityLabel(currentActivity);
            if (IsInterrupted) actText = "Interrupted";
            else if (!atDestination) actText = "Heading to " + DestinationLabel(currentActivity);
            label.text = displayName + "\n(" + actText + ")";
        }
    }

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
        return new YardSave.NpcRoutineData
        {
            npcId = npcId,
            x = transform.position.x,
            y = transform.position.y,
            activity = (int)currentActivity,
            staggerMinutes = staggerMinutes,
            hiddenAtHome = hiddenAtHome
        };
    }

    public void ApplySaved(YardSave.NpcRoutineData data, float currentGameMinutes)
    {
        if (data == null) return;
        staggerMinutes = data.staggerMinutes;
        BuildDefaultSchedule();
        seenGameMinutes = currentGameMinutes;
        // Place NPC cleanly according to the current saved game clock.
        SnapToTime(currentGameMinutes);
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
        return Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
    }
}

// Spawns the three placeholder townsfolk (two stallkeepers and one blacksmith) and their
// temporary home/workplace/meal markers near the starter clearing so routines are testable.
public class YardRoutineTown : MonoBehaviour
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
        if (Object.FindObjectOfType<YardRoutineTown>() != null) return;
        new GameObject("YardRoutineTown").AddComponent<YardRoutineTown>();
    }

    void Awake()
    {
        Current = this;
    }

    void Start()
    {
        SpawnPlaceholderTown();
    }

    void SpawnPlaceholderTown()
    {
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        YardTuning.RoutineGroup t = YardTuning.Current.routines != null ? YardTuning.Current.routines : new YardTuning.RoutineGroup();

        // Temporary town layout east of the starter clearing.
        Vector2 origin = new Vector2(t.townOriginOffsetTiles.x * tile, t.townOriginOffsetTiles.y * tile);
        Vector2 plaza = origin;
        Vector2 mealSpot = origin + new Vector2(0f, 3.5f * tile);

        Vector2 stallA = origin + new Vector2(-3.5f * tile, 1.5f * tile);
        Vector2 stallB = origin + new Vector2(3.5f * tile, 1.5f * tile);
        Vector2 forge = origin + new Vector2(0f, -3.5f * tile);

        Vector2 homeA = origin + new Vector2(-5.5f * tile, -2.5f * tile);
        Vector2 homeB = origin + new Vector2(5.5f * tile, -2.5f * tile);
        Vector2 homeC = origin + new Vector2(5.5f * tile, 4.5f * tile);

        SpawnMarker("Meal Spot (Tavern)", mealSpot, new Color(0.68f, 0.44f, 0.22f, 0.85f), tile);
        SpawnMarker("Market Stall A", stallA, new Color(0.32f, 0.56f, 0.36f, 0.85f), tile);
        SpawnMarker("Market Stall B", stallB, new Color(0.30f, 0.48f, 0.68f, 0.85f), tile);
        SpawnMarker("Blacksmith Forge", forge, new Color(0.46f, 0.36f, 0.34f, 0.85f), tile);
        SpawnMarker("Ada's Home", homeA, new Color(0.44f, 0.36f, 0.26f, 0.85f), tile);
        SpawnMarker("Bram's Home", homeB, new Color(0.44f, 0.36f, 0.26f, 0.85f), tile);
        SpawnMarker("Corin's Home", homeC, new Color(0.44f, 0.36f, 0.26f, 0.85f), tile);

        float maxStagger = Mathf.Clamp(t.maxStaggerMinutes, 0f, 30f);
        SpawnNpc("npc_ada", "Stallkeeper Ada", new Color(0.28f, 0.62f, 0.34f), 0f, homeA, stallA, mealSpot + new Vector2(-0.8f * tile, 0f), plaza);
        SpawnNpc("npc_bram", "Stallkeeper Bram", new Color(0.28f, 0.48f, 0.74f), maxStagger * 0.5f, homeB, stallB, mealSpot + new Vector2(0.8f * tile, 0f), plaza);
        SpawnNpc("npc_corin", "Blacksmith Corin", new Color(0.68f, 0.32f, 0.24f), maxStagger, homeC, forge, mealSpot + new Vector2(0f, -0.7f * tile), plaza);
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
        sr.sprite = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
        sr.sortingOrder = -12;

        var lblGo = new GameObject("Caption");
        lblGo.transform.SetParent(go.transform, false);
        lblGo.transform.localPosition = new Vector3(0f, -0.62f, 0f);
        lblGo.transform.localScale = Vector3.one * 0.048f;
        var tm = lblGo.AddComponent<TextMesh>();
        tm.text = caption;
        tm.alignment = TextAlignment.Center;
        tm.anchor = TextAnchor.UpperCenter;
        tm.fontSize = 32;
        tm.color = new Color(0.92f, 0.88f, 0.78f, 0.9f);
        var rend = lblGo.GetComponent<MeshRenderer>();
        if (rend != null) rend.sortingOrder = 4000;
    }

    public static List<YardSave.NpcRoutineData> CaptureAll()
    {
        var list = new List<YardSave.NpcRoutineData>();
        for (int i = 0; i < YardRoutine.ActiveNpcs.Count; i++)
            if (YardRoutine.ActiveNpcs[i] != null)
                list.Add(YardRoutine.ActiveNpcs[i].Capture());
        return list;
    }

    public static void RestoreAll(List<YardSave.NpcRoutineData> saved, float currentGameMinutes)
    {
        if (saved == null || saved.Count == 0)
        {
            for (int i = 0; i < YardRoutine.ActiveNpcs.Count; i++)
                if (YardRoutine.ActiveNpcs[i] != null)
                    YardRoutine.ActiveNpcs[i].SnapToTime(currentGameMinutes);
            return;
        }
        for (int i = 0; i < YardRoutine.ActiveNpcs.Count; i++)
        {
            YardRoutine npc = YardRoutine.ActiveNpcs[i];
            if (npc == null) continue;
            YardSave.NpcRoutineData match = null;
            for (int j = 0; j < saved.Count; j++)
            {
                if (saved[j] != null && saved[j].npcId == npc.NpcId) { match = saved[j]; break; }
            }
            if (match != null) npc.ApplySaved(match, currentGameMinutes);
            else npc.SnapToTime(currentGameMinutes);
        }
    }
}
