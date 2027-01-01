using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class YardTime : MonoBehaviour
{
    public static YardTime Current;
    public static event Action<float> OnForwardMinutes;

    // Four real seconds is one game minute. A full day is 1 hour 36 minutes.
    public float realSecondsPerGameMinute = 4f;

    public float GameMinutes { get; private set; }
    public int Day { get { return 1 + Mathf.FloorToInt(GameMinutes / 1440f); } }
    public int Hour { get { return Mathf.FloorToInt(GameMinutes / 60f) % 24; } }
    public int Minute { get { return Mathf.FloorToInt(GameMinutes) % 60; } }

    class Need
    {
        public string id;
        public float value;
        public float max;
        public float perMinute;
        public Action<float, float> changed;
    }

    class Pulse
    {
        public float every;
        public float acc;
        public Action tick;
    }

    readonly List<Need> needs = new List<Need>();
    readonly List<Pulse> pulses = new List<Pulse>();
    Text clock;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (UnityEngine.Object.FindObjectOfType<YardTime>() != null) return;
        if (YardSave.InMenu()) return;
        var go = new GameObject("YardTime");
        go.AddComponent<YardTime>();
    }

    void Awake()
    {
        Current = this;
        realSecondsPerGameMinute = YardTuning.Current.time.realSecondsPerGameMinute;
        GameMinutes = YardTuning.Current.time.startHour * 60f;
        YardSave.ApplyVolume();
    }

    void Start()
    {
        BuildClock();
    }

    void Update()
    {
        // The bracket keys do nothing while the player is asleep.
        if (YardSleep.IsSleeping) return;
        if (YardPauseMenu.BlocksInput) return;
        if (!YardWorldMap.BlocksInput)
        {
            if (Input.GetKeyDown(KeyCode.LeftBracket)) AddMinutes(-YardTuning.Current.time.skipMinutes);
            if (Input.GetKeyDown(KeyCode.RightBracket)) AddMinutes(YardTuning.Current.time.skipMinutes);
        }
        if (realSecondsPerGameMinute <= 0f) return;
        float step = Time.deltaTime / realSecondsPerGameMinute;
        GameMinutes += step;
        for (int i = 0; i < needs.Count; i++)
        {
            Need n = needs[i];
            float before = n.value;
            n.value = Mathf.Clamp(n.value + n.perMinute * step, 0f, n.max);
            if (n.changed != null && Mathf.Abs(n.value - before) > 0.0001f)
                n.changed(n.value, n.max);
        }
        for (int i = 0; i < pulses.Count; i++)
        {
            Pulse p = pulses[i];
            p.acc += step;
            while (p.acc >= p.every)
            {
                p.acc -= p.every;
                if (p.tick != null) p.tick();
            }
        }
        if (step > 0f && OnForwardMinutes != null) OnForwardMinutes(step);
        UpdateClockText();
    }

    public void SetGameMinutes(float minutes)
    {
        GameMinutes = Mathf.Max(0f, minutes);
        UpdateClockText();
    }

    // Clock bounds in screen pixels, measured from the top-left corner.
    public static Rect ClockScreenRect()
    {
        float canvasScale = Mathf.Sqrt(Mathf.Max(1f, Screen.width) / 1920f * Mathf.Max(1f, Screen.height) / 1080f);
        Vector2 pos = ClockPosition();
        Vector2 size = new Vector2(360f, 32f);
        if (Current != null && Current.clock != null)
        {
            RectTransform rt = Current.clock.rectTransform;
            if (rt.lossyScale.y > 0.0001f) canvasScale = rt.lossyScale.y;
            size = rt.sizeDelta;
            pos = rt.anchoredPosition;
        }
        float width = size.x * canvasScale;
        return new Rect(Screen.width + pos.x * canvasScale - width, -pos.y * canvasScale,
                        width, size.y * canvasScale);
    }

    static Vector2 ClockPosition()
    {
        Vector2 pos = YardTuning.Current.statusPanel.clockPosition;
        if (!YardCozyArt.UiEnabled) return pos;
        // Keep the clock cleanly below the compact minimal HUD so warning badges to the left never overlap it.
        return new Vector2(-12f, -(YardStatusPanel.CurrentHudHeight + 24f));
    }

    void UpdateClockText()
    {
        if (clock == null) return;
        string suffix = YardWeather.Current != null ? "   " + YardWeather.DisplayName : "";
        clock.text = "Day " + Day + "   " + Hour.ToString("00") + ":" + Minute.ToString("00") + suffix;
        clock.rectTransform.anchoredPosition = ClockPosition();
        FitClock();
    }

    void LateUpdate()
    {
        if (clock != null) UpdateClockText();
    }

    void FitClock()
    {
        RectTransform rt = clock.rectTransform;
        float scale = rt.lossyScale.x;
        if (scale <= 0.0001f)
            scale = Mathf.Sqrt(Mathf.Max(1f, Screen.width) / 1920f * Mathf.Max(1f, Screen.height) / 1080f);
        const float padding = 8f;
        Vector2 pos = ClockPosition();
        // Keep the right edge safely inside the screen at every resolution.
        pos.x = Mathf.Min(pos.x, -16f / scale);
        rt.anchoredPosition = pos;
        float available = Mathf.Max(1f, Screen.width / scale + pos.x - 16f / scale);

        clock.alignment = TextAnchor.UpperRight;
        clock.fontSize = 22;
        float preferred = clock.preferredWidth;
        while (preferred + 2f * padding > available && clock.fontSize > 12)
        {
            clock.fontSize--;
            preferred = clock.preferredWidth;
        }
        float width = Mathf.Min(available, Mathf.Max(600f, preferred + 2f * padding));
        clock.horizontalOverflow = HorizontalWrapMode.Wrap;
        Vector2 size = new Vector2(width, 32f);
        if (rt.sizeDelta != size) rt.sizeDelta = size;
        float height = Mathf.Max(32f, clock.preferredHeight + 4f);
        size = new Vector2(width, height);
        if (rt.sizeDelta != size) rt.sizeDelta = size;
    }

    public static void Set(string id, float value)
    {
        if (Current == null) return;
        Need n = Current.Find(id);
        if (n == null) return;
        n.value = Mathf.Clamp(value, 0f, n.max);
        if (n.changed != null) n.changed(n.value, n.max);
    }

    public void AddMinutes(float minutes)
    {
        float beforeClock = GameMinutes;
        float afterClock = Mathf.Max(0f, GameMinutes + minutes);
        bool rewind = minutes < 0f && afterClock < beforeClock;
        if (rewind)
        {
            foreach (YardCamp camp in YardCamp.ActiveCamps)
                if (camp != null) camp.FinishBeforeRewind();
            if (YardChunks.Current != null)
                YardChunks.Current.RewindUnloadedCampfires(beforeClock - afterClock);
            foreach (YardCamp camp in YardCamp.ActiveCamps)
                if (camp != null) camp.AfterRewind(afterClock);
        }
        GameMinutes = afterClock;
        float beforeSkip = beforeClock;
        for (int i = 0; i < needs.Count; i++)
        {
            Need n = needs[i];
            float before = n.value;
            n.value = Mathf.Clamp(n.value + n.perMinute * minutes, 0f, n.max);
            if (n.changed != null && Mathf.Abs(n.value - before) > 0.0001f)
                n.changed(n.value, n.max);
        }
        float forwarded = GameMinutes - beforeSkip;
        if (forwarded > 0f)
        {
            for (int i = 0; i < YardRoutine.ActiveNpcs.Count; i++)
                if (YardRoutine.ActiveNpcs[i] != null)
                    YardRoutine.ActiveNpcs[i].TimeSkipped(forwarded);
        }
        if (minutes > 0f && OnForwardMinutes != null) OnForwardMinutes(minutes);
        UpdateClockText();
    }

    public static void Watch(string id, float start, float max, float perGameMinute, Action<float, float> changed)
    {
        YardTime t = Ensure();
        Need n = t.Find(id);
        if (n == null)
        {
            n = new Need();
            n.id = id;
            t.needs.Add(n);
        }
        n.value = start;
        n.max = Mathf.Max(1f, max);
        n.perMinute = perGameMinute;
        n.changed = changed;
        if (changed != null) changed(n.value, n.max);
    }

    public static float Get(string id)
    {
        if (Current == null) return 0f;
        Need n = Current.Find(id);
        return n == null ? 0f : n.value;
    }

    // Changes how fast a watched need moves, per game minute. Negative drains, positive restores.
    public static void SetRate(string id, float perGameMinute)
    {
        if (Current == null) return;
        Need n = Current.Find(id);
        if (n == null) return;
        n.perMinute = perGameMinute;
    }

    public static void Change(string id, float amount)
    {
        if (Current == null) return;
        Need n = Current.Find(id);
        if (n == null) return;
        float before = n.value;
        n.value = Mathf.Clamp(n.value + amount, 0f, n.max);
        if (n.changed != null && Mathf.Abs(n.value - before) > 0.0001f)
            n.changed(n.value, n.max);
    }

    public static void Every(float gameMinutes, Action tick)
    {
        YardTime t = Ensure();
        var pulse = new Pulse();
        pulse.every = Mathf.Max(0.01f, gameMinutes);
        pulse.tick = tick;
        t.pulses.Add(pulse);
    }

    static YardTime Ensure()
    {
        if (Current != null) return Current;
        var go = new GameObject("YardTime");
        return go.AddComponent<YardTime>();
    }

    Need Find(string id)
    {
        for (int i = 0; i < needs.Count; i++)
            if (needs[i].id == id) return needs[i];
        return null;
    }

    void BuildClock()
    {
        var canvasGo = new GameObject("TimeCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 80;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var go = new GameObject("Clock");
        go.transform.SetParent(canvasGo.transform, false);
        clock = go.AddComponent<Text>();
        clock.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (clock.font == null) clock.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        clock.fontSize = 22;
        clock.alignment = TextAnchor.UpperRight;
        clock.color = new Color(0.96f, 0.94f, 0.88f, 1f);
        clock.horizontalOverflow = HorizontalWrapMode.Overflow;
        clock.verticalOverflow = VerticalWrapMode.Overflow;
        clock.raycastTarget = false;
        var rt = clock.rectTransform;
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = ClockPosition();
        rt.sizeDelta = new Vector2(360f, 32f);
        clock.text = "Day 1   06:00";
        UpdateClockText();
    }
}
