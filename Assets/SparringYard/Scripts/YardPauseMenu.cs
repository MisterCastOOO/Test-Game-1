using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Minimal pause menu showing the current world's seed. Read keys before other game input.
[DefaultExecutionOrder(-100)]
public class YardPauseMenu : MonoBehaviour
{
    static YardPauseMenu current;
    Font font;
    GameObject overlay;
    Text seedLabel;
    Text hintLabel;
    bool open;
    int changedFrame = -1;
    float previousTimeScale = 1f;

    static readonly Color Ink = new Color(0.95f, 0.91f, 0.82f, 1f);
    static readonly Color Gold = new Color(0.86f, 0.72f, 0.38f, 1f);
    static readonly Color Wood = new Color(0.28f, 0.20f, 0.12f, 1f);
    static readonly Color WoodHover = new Color(0.40f, 0.30f, 0.16f, 1f);

    public static bool IsOpen { get { return current != null && current.open; } }
    public static bool BlocksInput
    {
        get { return current != null && (current.open || current.changedFrame == Time.frameCount); }
    }

    public static KeyCode PauseKey
    {
        get
        {
            YardTuning.SeedMenuGroup tuning = YardTuning.Current.seedMenu;
            return tuning != null && tuning.pauseKey != KeyCode.None ? tuning.pauseKey : KeyCode.Escape;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
        Enter(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != YardSave.YardScene) return;
        if (FindObjectOfType<YardPauseMenu>() != null) return;
        new GameObject("YardPauseMenu").AddComponent<YardPauseMenu>();
    }

    void Awake()
    {
        current = this;
    }

    void Update()
    {
        if (!Input.GetKeyDown(PauseKey)) return;
        if (open)
        {
            Resume();
            return;
        }
        // Escape already cancels moving a campfire. Keep that action first.
        // Campfires ignore Escape during death, so allow the pause menu to open then.
        if (PauseKey == KeyCode.Escape)
        {
            if (YardInteract.EscConsumed || YardWorldMap.BlocksInput) return;
            YardPack pack = FindObjectOfType<YardPack>();
            if (pack != null && (pack.DropPickerOpen || pack.Holding)) return;
            if (YardCamp.IsMoving && !YardSkills.BlocksInput && !YardDeath.InDeath) return;
        }
        Pause();
    }

    void Pause()
    {
        if (overlay == null) Build();
        if (FindObjectOfType<EventSystem>() == null)
        {
            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            events.AddComponent<StandaloneInputModule>();
        }
        YardChunks chunks = YardChunks.Current;
        seedLabel.text = chunks != null
            ? "World seed: " + chunks.WorldSeed.ToString(CultureInfo.InvariantCulture)
            : "World seed unavailable";
        if (chunks == null)
            hintLabel.text = "";
        else if (!chunks.UsesBiomes)
            hintLabel.text = "Old forest world. A new game with this seed will differ.";
        else
            hintLabel.text = "Enter this number in a New Game to replay this world.";
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        open = true;
        changedFrame = Time.frameCount;
        overlay.SetActive(true);

        TopDownWalker player = FindObjectOfType<TopDownWalker>();
        if (player != null && player.Defense != null) player.Defense.ReleaseBlock();
    }

    void Resume()
    {
        if (!open) return;
        Time.timeScale = previousTimeScale;
        open = false;
        changedFrame = Time.frameCount;
        if (overlay != null) overlay.SetActive(false);
    }

    void OnDestroy()
    {
        if (open) Time.timeScale = previousTimeScale;
        if (current == this) current = null;
    }

    void Build()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        var canvasGo = new GameObject("PauseCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        overlay = Panel(canvasGo.transform, Vector2.zero, Vector2.zero);
        overlay.name = "PauseOverlay";
        overlay.GetComponent<Image>().color = new Color(0.09f, 0.07f, 0.05f, 0.75f);
        overlay.GetComponent<Image>().raycastTarget = true;
        var stretch = overlay.GetComponent<RectTransform>();
        stretch.anchorMin = Vector2.zero;
        stretch.anchorMax = Vector2.one;
        stretch.offsetMin = Vector2.zero;
        stretch.offsetMax = Vector2.zero;

        var panel = Panel(overlay.transform, Vector2.zero, new Vector2(760f, 440f));
        panel.GetComponent<Image>().color = new Color(0.16f, 0.12f, 0.08f, 1f);
        Label(panel.transform, "Paused", 52, Gold, new Vector2(0f, 145f), new Vector2(700f, 70f), FontStyle.Bold);
        seedLabel = Label(panel.transform, "", 32, Ink, new Vector2(0f, 55f), new Vector2(700f, 50f), FontStyle.Normal);
        hintLabel = Label(panel.transform, "Enter this number in a New Game to replay this world.", 22, Ink, new Vector2(0f, 0f), new Vector2(700f, 40f), FontStyle.Normal);

        var buttonGo = Panel(panel.transform, new Vector2(0f, -120f), new Vector2(360f, 64f));
        buttonGo.name = "Resume";
        var image = buttonGo.GetComponent<Image>();
        image.color = Wood;
        var button = buttonGo.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = Wood;
        colors.highlightedColor = WoodHover;
        colors.pressedColor = WoodHover;
        colors.selectedColor = Wood;
        button.colors = colors;
        button.onClick.AddListener(Resume);
        Label(buttonGo.transform, "Resume", 28, Ink, Vector2.zero, new Vector2(340f, 64f), FontStyle.Bold);
        overlay.SetActive(false);
    }

    Text Label(Transform parent, string text, int size, Color color, Vector2 pos, Vector2 sizeDelta, FontStyle style)
    {
        var go = new GameObject("Label");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = sizeDelta;
        var label = go.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.fontStyle = style;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = color;
        label.text = text;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        return label;
    }

    GameObject Panel(Transform parent, Vector2 pos, Vector2 size)
    {
        var go = new GameObject("Panel");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        go.AddComponent<Image>().color = Wood;
        return go;
    }
}
