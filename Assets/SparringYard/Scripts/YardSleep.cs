using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Sleeping beside a lit campfire at night. Right-clicking a lit campfire offers Sleep
// (see YardCamp.OpenMenu). Sleeping fades the screen out, moves the clock to the wake
// hour (06:00) of the coming morning, restores sleep and some health, and fades back in.
// Hunger and thirst keep draining through the skipped time at their normal rates.
// The sleep need itself lives on TopDownWalker; its bar is drawn by YardHud.
public class YardSleep : MonoBehaviour
{
    public static YardSleep Current;

    bool sleeping;
    Image fade;
    TopDownWalker player;

    bool safeInShelter;
    // True from choosing Sleep until the screen has faded back in.
    public static bool IsSleeping { get { return Current != null && Current.sleeping; } }
    // True while sleeping inside a finished camp shelter (safe from enemies).
    public static bool IsSafeInShelter { get { return Current != null && Current.sleeping && Current.safeInShelter; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (Object.FindObjectOfType<YardSleep>() != null) return;
        if (YardSave.InMenu()) return;
        new GameObject("YardSleep").AddComponent<YardSleep>();
    }

    void Awake()
    {
        Current = this;
    }

    // Night runs from nightStartHour (20:00) up to, but not including, nightEndHour (05:00).
    public static bool IsNight()
    {
        YardTime time = YardTime.Current;
        if (time == null) return false;
        YardTuning.SleepGroup sleep = YardTuning.Current.sleep;
        float hour = Repeat(time.GameMinutes / 60f, 24f);
        float start = Repeat(sleep.nightStartHour, 24f);
        float end = Repeat(sleep.nightEndHour, 24f);
        if (start > end) return hour >= start || hour < end;
        return hour >= start && hour < end;
    }

    // Sleep is offered only beside a lit campfire, at night.
    public static bool CanSleepAt(YardCamp camp)
    {
        if (camp == null || !camp.IsLit || IsSleeping || !IsNight()) return false;
        TopDownWalker walker = Object.FindObjectOfType<TopDownWalker>();
        if (walker == null || !walker.Alive) return false;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        return Vector2.Distance(camp.transform.position, walker.Feet()) <= tile * YardTuning.Current.sleep.sleepRangeTiles;
    }

    enum Phase { Out, Hold, In }
    Phase phase;
    float phaseT;

    public static void Begin(YardCamp camp)
    {
        if (!CanSleepAt(camp) || Current == null) return;
        Current.sleeping = true;
        Current.safeInShelter = false;
        Current.player = Object.FindObjectOfType<TopDownWalker>();
        Current.BuildFade();
        Current.phase = Phase.Out;
        Current.phaseT = 0f;
    }

    public static void BeginAtBed(YardBuild bed)
    {
        if (bed == null || Current == null || IsSleeping || !IsNight()) return;
        if (!YardBuild.IsBedSheltered(bed)) return;
        TopDownWalker walker = Object.FindObjectOfType<TopDownWalker>();
        if (walker == null || !walker.Alive) return;
        YardDeath.RememberBed(bed);
        Current.sleeping = true;
        Current.safeInShelter = true;
        Current.player = walker;
        Current.BuildFade();
        Current.phase = Phase.Out;
        Current.phaseT = 0f;
    }

    // A rented tavern bed: same night's sleep as a sheltered bed, without needing a built shelter.
    public static void BeginAtTavern()
    {
        if (Current == null || IsSleeping || !IsNight()) return;
        TopDownWalker walker = Object.FindObjectOfType<TopDownWalker>();
        if (walker == null || !walker.Alive) return;
        Current.sleeping = true;
        Current.safeInShelter = true;
        Current.player = walker;
        Current.BuildFade();
        Current.phase = Phase.Out;
        Current.phaseT = 0f;
    }

    float HalfFade()
    {
        return Mathf.Max(0.01f, YardTuning.Current.sleep.fadeSeconds * 0.5f);
    }

    void Update()
    {
        if (!sleeping) return;
        phaseT += Time.deltaTime;
        if (phase == Phase.Out)
        {
            float k = Mathf.Clamp01(phaseT / HalfFade());
            SetAlpha(k);
            if (k >= 1f)
            {
                ApplySleep();
                phase = Phase.Hold;
                phaseT = 0f;
            }
        }
        else if (phase == Phase.Hold)
        {
            // Hold the black screen for a moment so the clock change is hidden.
            SetAlpha(1f);
            if (phaseT >= 0.25f)
            {
                phase = Phase.In;
                phaseT = 0f;
            }
        }
        else
        {
            float k = Mathf.Clamp01(phaseT / HalfFade());
            SetAlpha(1f - k);
            if (k >= 1f)
            {
                if (fade != null) fade.gameObject.SetActive(false);
                sleeping = false;
                safeInShelter = false;
            }
        }
    }

    void ApplySleep()
    {
        YardTime time = YardTime.Current;
        if (time == null || player == null) return;
        YardTuning.SleepGroup tune = YardTuning.Current.sleep;

        // The coming wake hour: today's if it is still ahead (sleeping after midnight), otherwise tomorrow's.
        float now = time.GameMinutes;
        float dayStart = Mathf.Floor(now / 1440f) * 1440f;
        float wake = dayStart + tune.wakeHour * 60f;
        if (wake <= now + 0.001f) wake += 1440f;
        float minutes = wake - now;
        float hours = minutes / 60f;

        // Hunger and thirst drain normally through AddMinutes. Sleep is switched to its
        // asleep rate for the jump, then put back to its awake rate.
        float asleepPerMinute = (tune.sleepRestorePerHour * YardCharacterData.SleepRestoreMultiplier()) / 60f;
        float awakePerMinute = -tune.sleepDrainPerHour / 60f;
        YardTime.SetRate("sleep", asleepPerMinute);
        time.AddMinutes(minutes);
        YardTime.SetRate("sleep", awakePerMinute);

        player.RestFromSleep(tune.healthPerHourSlept * hours);
        YardMind.OnSleepUntilMorning();
    }

    static float Repeat(float value, float length)
    {
        return value - Mathf.Floor(value / length) * length;
    }

    void SetAlpha(float a)
    {
        if (fade != null) fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a));
    }

    void BuildFade()
    {
        if (fade != null)
        {
            fade.gameObject.SetActive(true);
            SetAlpha(0f);
            return;
        }
        var canvasGo = new GameObject("SleepFadeCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var go = new GameObject("SleepFade");
        go.transform.SetParent(canvasGo.transform, false);
        fade = go.AddComponent<Image>();
        fade.raycastTarget = true;
        var rt = fade.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        SetAlpha(0f);
    }
}
