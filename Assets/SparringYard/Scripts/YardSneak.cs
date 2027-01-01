using UnityEngine;
using UnityEngine.UI;

// Sneaking (card/sneaking).
// Press the sneak key (C by default, set in YardTuning) to toggle sneaking.
// While sneaking the player walks slower and cannot run, and enemies and animals
// notice the player from a shorter distance.
//
// Detection hook for AI. Any enemy or animal decides whether it notices the player with:
//     YardDetection.NoticesPlayer(myPosition, myBaseDetectionTiles)
// or reads the player's current detection range with:
//     YardDetection.PlayerDetectionRangeTiles(myBaseDetectionTiles)
// Both already include the sneak reduction, so AI never needs to know about the toggle.
public class YardSneak : MonoBehaviour
{
    static YardSneak current;
    bool sneaking;
    Text label;

    public static YardTuning.SneakGroup T { get { return YardTuning.Current.sneak; } }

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
        current = FindObjectOfType<YardSneak>();
        if (current == null) current = new GameObject("YardSneak").AddComponent<YardSneak>();
        current.sneaking = false;
    }

    static YardSneak Ensure()
    {
        if (current == null) current = FindObjectOfType<YardSneak>();
        return current;
    }

    public static bool IsSneaking
    {
        get { YardSneak s = Ensure(); return s != null && s.sneaking; }
    }

    // Movement speed multiplier while sneaking (1 when not sneaking).
    public static float MoveMultiplier
    {
        get { return IsSneaking ? Mathf.Clamp(T.sneakMoveFraction, 0.05f, 1f) : 1f; }
    }

    // Saved with the game. Old saves have no value and load as not sneaking.
    public static bool Capture()
    {
        return IsSneaking;
    }

    public static void Restore(bool value)
    {
        YardSneak s = Ensure();
        if (s != null) s.sneaking = value;
    }

    void Awake()
    {
        if (current == null) current = this;
    }

    void Update()
    {
        TopDownWalker player = FindObjectOfType<TopDownWalker>();
        if (player == null || !player.Alive || YardDeath.InDeath || YardSleep.IsSleeping) return;
        if (YardSkills.BlocksInput) return;
        KeyCode key = T.sneakKey;
        if (YardPlayerMapMarkers.TypingLabel) return;
        if (key != KeyCode.None && Input.GetKeyDown(key)) sneaking = !sneaking;
    }

    void LateUpdate()
    {
        if (!sneaking)
        {
            if (label != null && label.gameObject.activeSelf) label.gameObject.SetActive(false);
            return;
        }
        if (label == null) BuildLabel();
        if (label != null && !label.gameObject.activeSelf) label.gameObject.SetActive(true);
    }

    void BuildLabel()
    {
        var canvasGo = new GameObject("SneakCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 139;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var go = new GameObject("Sneaking");
        go.transform.SetParent(canvasGo.transform, false);
        label = go.AddComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (label.font == null) label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        label.fontSize = 24;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color(0.8f, 0.9f, 1f);
        label.raycastTarget = false;
        label.text = "Sneaking";
        var rt = label.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 160f);
        rt.sizeDelta = new Vector2(300f, 36f);
    }
}

// How far away the player can be noticed. AI should use this instead of a fixed distance.
public static class YardDetection
{
    // The distance, in tiles, at which an observer with this normal detection range notices the player.
    public static float PlayerDetectionRangeTiles(float baseRangeTiles)
    {
        float range = Mathf.Max(0f, baseRangeTiles);
        if (YardSneak.IsSneaking)
            range *= Mathf.Clamp01(YardSneak.T.sneakDetectionFraction);
        return range;
    }

    // True when an observer at this position, with this normal detection range, notices the player now.
    public static bool NoticesPlayer(Vector2 observerPosition, float baseRangeTiles)
    {
        TopDownWalker player = Object.FindObjectOfType<TopDownWalker>();
        if (player == null || !player.Alive) return false;
        float tile = Mathf.Max(0.0001f, YardFit.TileWorld());
        float range = PlayerDetectionRangeTiles(baseRangeTiles) * tile;
        return ((Vector2)player.transform.position - observerPosition).sqrMagnitude <= range * range;
    }

    // 1 normally, or the sneak fraction while sneaking. For AI that scales distances itself.
    public static float PlayerDetectionMultiplier
    {
        get { return YardSneak.IsSneaking ? Mathf.Clamp01(YardSneak.T.sneakDetectionFraction) : 1f; }
    }
}
